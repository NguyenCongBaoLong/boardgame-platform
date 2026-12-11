using System.Collections.Concurrent;
using System.Security.Cryptography;
using BoardGame.Api.Contracts;
using BoardGame.Api.Hubs;
using BoardGame.Api.Persistence;
using BoardGame.Engine;
using BoardGame.Engine.Models;
using BoardGame.Engine.Nana;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Services;

public sealed class NanaRoomManager
{
    private const string RoomCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private sealed class NanaRoomSession(NanaGameState state)
    {
        public NanaGameState State { get; } = state;
        public SemaphoreSlim Lock { get; } = new(1, 1);
        public Dictionary<string, HashSet<string>> PlayerConnections { get; } = [];
        public DateTimeOffset LastActivityUtc { get; set; } = DateTimeOffset.UtcNow;
        public bool BotTaskScheduled { get; set; }
        public bool MismatchTimerScheduled { get; set; }
    }

    private readonly NanaEngine _engine;
    private readonly IRandomProvider _random;
    private readonly INanaSnapshotStore _snapshotStore;
    private readonly IHubContext<NanaHub> _hubContext;
    private readonly ILogger<NanaRoomManager> _logger;

    private readonly ConcurrentDictionary<string, NanaRoomSession> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (string RoomCode, string PlayerId)> _connections = new();

    public NanaRoomManager(
        NanaEngine engine,
        IRandomProvider random,
        INanaSnapshotStore snapshotStore,
        IHubContext<NanaHub> hubContext,
        ILogger<NanaRoomManager> logger)
    {
        _engine = engine;
        _random = random;
        _snapshotStore = snapshotStore;
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task<(RoomAuthResponse? Auth, string? Error)> CreateRoomAsync(
        string displayName,
        CancellationToken ct = default)
    {
        var trimmed = (displayName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed)) return (null, "Vui lòng nhập tên hiển thị.");

        string roomCode;
        do
        {
            roomCode = GenerateRoomCode();
        } while (_rooms.ContainsKey(roomCode));

        var playerId = $"na-{Guid.NewGuid():N}"[..10];
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

        var state = _engine.CreateRoom(roomCode, playerId, trimmed, token);
        var session = new NanaRoomSession(state);
        _rooms[roomCode] = session;

        await _snapshotStore.SaveSnapshotAsync(state, ct);
        return (new RoomAuthResponse(roomCode, playerId, token, state.Players[0].DisplayName), null);
    }

    public async Task<PartyGameLaunchResult> CreateFromPartyAsync(
        IReadOnlyList<PartyMemberSeed> members,
        CancellationToken ct = default)
    {
        var host = members.FirstOrDefault(m => m.IsHost) ?? members.FirstOrDefault(m => !m.IsBot);
        if (host is null) return PartyGameLaunchResult.Fail("Cần ít nhất 1 chủ phòng.");

        string roomCode;
        do { roomCode = GenerateRoomCode(); } while (_rooms.ContainsKey(roomCode));

        var hostPlayerId = $"na-{Guid.NewGuid():N}"[..10];
        var hostToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var state = _engine.CreateRoom(roomCode, hostPlayerId, host.DisplayName, hostToken);
        var creds = new Dictionary<string, PartyGameCredentials>
        {
            [host.PartyMemberId] = new(roomCode, hostPlayerId, hostToken, host.DisplayName)
        };

        foreach (var m in members)
        {
            if (m.PartyMemberId == host.PartyMemberId) continue;
            if (m.IsBot)
            {
                var r = _engine.AddBot(state, hostPlayerId);
                if (!r.Success) return PartyGameLaunchResult.Fail(r.Error ?? "Không thể thêm máy.");
            }
            else
            {
                var pid = $"na-{Guid.NewGuid():N}"[..10];
                var tk = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
                var r = _engine.JoinRoom(state, pid, m.DisplayName, tk);
                if (!r.Success) return PartyGameLaunchResult.Fail(r.Error ?? "Không thể thêm người chơi.");
                creds[m.PartyMemberId] = new(roomCode, pid, tk, m.DisplayName);
            }
        }

        var startRes = _engine.StartGame(state, hostPlayerId);
        if (!startRes.Success) return PartyGameLaunchResult.Fail(startRes.Error ?? "Không thể bắt đầu Nana.");

        var session = new NanaRoomSession(state);
        _rooms[roomCode] = session;
        await _snapshotStore.SaveSnapshotAsync(state, ct);
        return new PartyGameLaunchResult(true, roomCode, creds);
    }

    public async Task<(RoomAuthResponse? Auth, string? Error)> JoinRoomAsync(
        string roomCode,
        string displayName,
        CancellationToken ct = default)
    {
        var normalized = (roomCode ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalized)) return (null, "Mã phòng không hợp lệ.");

        var session = await GetOrLoadRoomAsync(normalized, ct);
        if (session is null) return (null, $"Không tìm thấy phòng Nana {normalized}.");

        var playerId = $"na-{Guid.NewGuid():N}"[..10];
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

        await session.Lock.WaitAsync(ct);
        try
        {
            var trimmedName = (displayName ?? string.Empty).Trim();
            var existing = session.State.Players.FirstOrDefault(p =>
                !p.IsBot &&
                string.Equals(p.DisplayName, trimmedName, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                var hasActiveConn = session.PlayerConnections.TryGetValue(existing.PlayerId, out var conns) && conns.Count > 0;
                if (!hasActiveConn || !existing.IsConnected)
                {
                    session.LastActivityUtc = DateTimeOffset.UtcNow;
                    return (new RoomAuthResponse(normalized, existing.PlayerId, existing.ReconnectToken, existing.DisplayName), null);
                }
                if (session.State.Phase != NanaPhase.WaitingForPlayers)
                {
                    return (null, $"Người chơi '{existing.DisplayName}' vẫn đang trực tuyến trong phòng.");
                }
            }

            var result = _engine.JoinRoom(session.State, playerId, trimmedName, token);
            if (!result.Success)
            {
                var err = session.State.Phase != NanaPhase.WaitingForPlayers
                    ? "Ván đấu đã bắt đầu. Nếu bạn vừa bị thoát ra, hãy nhập đúng tên cũ để vào lại ghế của mình!"
                    : result.Error;
                return (null, err);
            }

            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await _snapshotStore.SaveSnapshotAsync(session.State, ct);
            await BroadcastStateLockedAsync(session);

            var joined = session.State.Players.First(p => p.PlayerId == playerId);
            return (new RoomAuthResponse(normalized, playerId, token, joined.DisplayName), null);
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task<HubActionResult> ConnectPlayerAsync(
        string connectionId,
        string roomCode,
        string playerId,
        string reconnectToken)
    {
        var normalized = (roomCode ?? string.Empty).Trim().ToUpperInvariant();
        var session = await GetOrLoadRoomAsync(normalized);
        if (session is null) return HubActionResult.Fail($"Không tìm thấy phòng Nana {normalized}.");

        await session.Lock.WaitAsync();
        try
        {
            var player = session.State.Players.FirstOrDefault(p => p.PlayerId == playerId);
            if (player is null || !string.Equals(player.ReconnectToken, reconnectToken, StringComparison.Ordinal))
            {
                return HubActionResult.Fail("Phiên đăng nhập phòng không hợp lệ hoặc đã hết hạn.");
            }

            if (!session.PlayerConnections.TryGetValue(playerId, out var set))
            {
                set = [];
                session.PlayerConnections[playerId] = set;
            }

            set.Add(connectionId);
            _connections[connectionId] = (normalized, playerId);
            session.LastActivityUtc = DateTimeOffset.UtcNow;

            _engine.SetConnectionStatus(session.State, playerId, true);
            await BroadcastStateLockedAsync(session);

            if (session.State.Phase == NanaPhase.MismatchPause)
            {
                ScheduleMismatchResolveLocked(session);
            }
            else
            {
                ScheduleBotIfNeededLocked(session);
            }

            return HubActionResult.Success();
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task DisconnectPlayerAsync(string connectionId)
    {
        if (!_connections.TryRemove(connectionId, out var info)) return;
        if (!_rooms.TryGetValue(info.RoomCode, out var session)) return;

        await session.Lock.WaitAsync();
        try
        {
            if (session.PlayerConnections.TryGetValue(info.PlayerId, out var set))
            {
                set.Remove(connectionId);
                if (set.Count == 0)
                {
                    session.PlayerConnections.Remove(info.PlayerId);
                    session.LastActivityUtc = DateTimeOffset.UtcNow;
                    _engine.SetConnectionStatus(session.State, info.PlayerId, false);
                    await BroadcastStateLockedAsync(session);
                }
            }
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task<HubActionResult> ExecuteCommandAsync(
        string connectionId,
        Func<NanaGameState, string, EngineResult> command)
    {
        if (!_connections.TryGetValue(connectionId, out var info))
        {
            return HubActionResult.Fail("Bạn chưa kết nối vào phòng Nana nào.");
        }

        if (!_rooms.TryGetValue(info.RoomCode, out var session))
        {
            return HubActionResult.Fail("Phòng Nana không tồn tại.");
        }

        await session.Lock.WaitAsync();
        try
        {
            var result = command(session.State, info.PlayerId);
            if (!result.Success) return HubActionResult.Fail(result.Error ?? "Thao tác không hợp lệ.");

            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await _snapshotStore.SaveSnapshotAsync(session.State);
            await BroadcastStateLockedAsync(session);

            if (session.State.Phase == NanaPhase.MismatchPause)
            {
                ScheduleMismatchResolveLocked(session);
            }
            else
            {
                ScheduleBotIfNeededLocked(session);
            }

            return HubActionResult.Success();
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task<int> EvictIdleRoomsAsync(TimeSpan idleTimeout, CancellationToken ct = default)
    {
        var cutoff = DateTimeOffset.UtcNow - idleTimeout;
        var evicted = 0;

        foreach (var (roomCode, session) in _rooms)
        {
            if (ct.IsCancellationRequested) break;
            if (session.LastActivityUtc > cutoff) continue;
            if (!await session.Lock.WaitAsync(0, ct)) continue;

            try
            {
                var hasConnections = session.PlayerConnections.Values.Any(set => set.Count > 0);
                if (!hasConnections && session.LastActivityUtc <= cutoff)
                {
                    if (_rooms.TryRemove(roomCode, out _)) evicted++;
                }
            }
            finally
            {
                session.Lock.Release();
            }
        }

        return evicted;
    }

    private void ScheduleMismatchResolveLocked(NanaRoomSession session)
    {
        if (session.MismatchTimerScheduled || session.State.Phase != NanaPhase.MismatchPause) return;

        session.MismatchTimerScheduled = true;
        var expectedVersion = session.State.StateVersion;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(NanaEngine.MismatchRevealDuration);
                await session.Lock.WaitAsync();
                try
                {
                    session.MismatchTimerScheduled = false;
                    if (session.State.StateVersion != expectedVersion ||
                        session.State.Phase != NanaPhase.MismatchPause)
                    {
                        return;
                    }

                    var res = _engine.ResolveMismatchPause(session.State);
                    if (res.Success)
                    {
                        session.LastActivityUtc = DateTimeOffset.UtcNow;
                        await _snapshotStore.SaveSnapshotAsync(session.State);
                        await BroadcastStateLockedAsync(session);
                        ScheduleBotIfNeededLocked(session);
                    }
                }
                finally
                {
                    session.Lock.Release();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error resolving Nana mismatch pause for room {RoomCode}", session.State.RoomCode);
            }
        });
    }

    private void ScheduleBotIfNeededLocked(NanaRoomSession session)
    {
        if (session.BotTaskScheduled || !NanaBot.NeedsBotAction(session.State)) return;

        session.BotTaskScheduled = true;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(750);
                await session.Lock.WaitAsync();
                try
                {
                    session.BotTaskScheduled = false;
                    if (!NanaBot.NeedsBotAction(session.State)) return;

                    var botResult = NanaBot.ExecuteOneBotStep(_engine, session.State, _random);
                    if (botResult is { Success: true })
                    {
                        session.LastActivityUtc = DateTimeOffset.UtcNow;
                        await _snapshotStore.SaveSnapshotAsync(session.State);
                        await BroadcastStateLockedAsync(session);

                        if (session.State.Phase == NanaPhase.MismatchPause)
                        {
                            ScheduleMismatchResolveLocked(session);
                        }
                        else
                        {
                            ScheduleBotIfNeededLocked(session);
                        }
                    }
                }
                finally
                {
                    session.Lock.Release();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error executing Nana bot step for room {RoomCode}", session.State.RoomCode);
            }
        });
    }

    private async Task<NanaRoomSession?> GetOrLoadRoomAsync(string roomCode, CancellationToken ct = default)
    {
        if (_rooms.TryGetValue(roomCode, out var existing)) return existing;
        var loaded = await _snapshotStore.LoadSnapshotAsync(roomCode, ct);
        if (loaded is null) return null;
        return _rooms.GetOrAdd(roomCode, new NanaRoomSession(loaded));
    }

    private async Task BroadcastStateLockedAsync(NanaRoomSession session)
    {
        var tasks = new List<Task>();
        foreach (var (playerId, connIds) in session.PlayerConnections)
        {
            if (connIds.Count == 0) continue;
            var projected = NanaStateProjector.ProjectFor(session.State, playerId);
            foreach (var connId in connIds)
            {
                tasks.Add(_hubContext.Clients.Client(connId).SendAsync("NanaStateUpdated", projected));
            }
        }
        if (tasks.Count > 0) await Task.WhenAll(tasks);
    }

    private static string GenerateRoomCode()
    {
        Span<char> chars = stackalloc char[6];
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = RoomCodeAlphabet[RandomNumberGenerator.GetInt32(RoomCodeAlphabet.Length)];
        }
        return new string(chars);
    }
}
