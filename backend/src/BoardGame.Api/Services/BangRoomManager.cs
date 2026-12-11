using System.Collections.Concurrent;
using System.Security.Cryptography;
using BoardGame.Api.Contracts;
using BoardGame.Api.Hubs;
using BoardGame.Api.Persistence;
using BoardGame.Engine.Bang;
using BoardGame.Engine.Models;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Services;

public sealed class BangRoomManager
{
    private const string RoomCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private sealed class BangRoomSession(BangGameState state)
    {
        public BangGameState State { get; } = state;
        public SemaphoreSlim Lock { get; } = new(1, 1);
        public Dictionary<string, HashSet<string>> PlayerConnections { get; } = [];
        public DateTimeOffset LastActivityUtc { get; set; } = DateTimeOffset.UtcNow;
        public bool BotTaskScheduled { get; set; }
    }

    private readonly BangEngine _engine;
    private readonly IBangSnapshotStore _snapshotStore;
    private readonly IHubContext<BangHub> _hubContext;
    private readonly ILogger<BangRoomManager> _logger;

    private readonly ConcurrentDictionary<string, BangRoomSession> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (string RoomCode, string PlayerId)> _connections = new();

    public BangRoomManager(
        BangEngine engine,
        IBangSnapshotStore snapshotStore,
        IHubContext<BangHub> hubContext,
        ILogger<BangRoomManager> logger)
    {
        _engine = engine;
        _snapshotStore = snapshotStore;
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task<(RoomAuthResponse? Auth, string? Error)> CreateRoomAsync(
        string displayName,
        CancellationToken ct = default)
    {
        var trimmed = (displayName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return (null, "Vui lòng nhập tên hiển thị.");
        }

        string roomCode;
        do
        {
            roomCode = GenerateRoomCode();
        } while (_rooms.ContainsKey(roomCode));

        var playerId = $"b-{Guid.NewGuid():N}"[..10];
        var reconnectToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

        var state = _engine.CreateRoom(roomCode, playerId, trimmed, reconnectToken);
        var session = new BangRoomSession(state);
        _rooms[roomCode] = session;

        await _snapshotStore.SaveSnapshotAsync(state, ct);
        return (new RoomAuthResponse(roomCode, playerId, reconnectToken, state.Players[0].DisplayName), null);
    }

    public async Task<PartyGameLaunchResult> CreateFromPartyAsync(
        IReadOnlyList<PartyMemberSeed> members,
        IReadOnlyCollection<string>? enabledExpansions = null,
        CancellationToken ct = default)
    {
        var host = members.FirstOrDefault(m => m.IsHost) ?? members.FirstOrDefault(m => !m.IsBot);
        if (host is null) return PartyGameLaunchResult.Fail("Cần ít nhất 1 chủ phòng.");

        string roomCode;
        do { roomCode = GenerateRoomCode(); } while (_rooms.ContainsKey(roomCode));

        var hostPlayerId = $"b-{Guid.NewGuid():N}"[..10];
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
                var pid = $"b-{Guid.NewGuid():N}"[..10];
                var tk = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
                var r = _engine.JoinRoom(state, pid, m.DisplayName, tk);
                if (!r.Success) return PartyGameLaunchResult.Fail(r.Error ?? "Không thể thêm người chơi.");
                creds[m.PartyMemberId] = new(roomCode, pid, tk, m.DisplayName);
            }
        }

        var startRes = _engine.StartGame(state, hostPlayerId, enabledExpansions);
        if (!startRes.Success) return PartyGameLaunchResult.Fail(startRes.Error ?? "Không thể bắt đầu BANG!.");

        var session = new BangRoomSession(state);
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
        if (session is null) return (null, $"Không tìm thấy phòng BANG! {normalized}.");

        var playerId = $"b-{Guid.NewGuid():N}"[..10];
        var reconnectToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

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
                if (session.State.Phase != BangPhase.WaitingForPlayers)
                {
                    return (null, $"Người chơi '{existing.DisplayName}' vẫn đang trực tuyến trong phòng.");
                }
            }

            var result = _engine.JoinRoom(session.State, playerId, trimmedName, reconnectToken);
            if (!result.Success)
            {
                var err = session.State.Phase != BangPhase.WaitingForPlayers
                    ? "Ván đấu đã bắt đầu. Nếu bạn vừa bị thoát ra, hãy nhập đúng tên cũ để vào lại ghế của mình!"
                    : result.Error;
                return (null, err);
            }

            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await _snapshotStore.SaveSnapshotAsync(session.State, ct);
            await BroadcastStateLockedAsync(session);

            var joined = session.State.Players.First(p => p.PlayerId == playerId);
            return (new RoomAuthResponse(normalized, playerId, reconnectToken, joined.DisplayName), null);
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
        if (session is null) return HubActionResult.Fail($"Không tìm thấy phòng BANG! {normalized}.");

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
        Func<BangGameState, string, EngineResult> command)
    {
        if (!_connections.TryGetValue(connectionId, out var info))
        {
            return HubActionResult.Fail("Bạn chưa kết nối vào phòng BANG! nào.");
        }

        if (!_rooms.TryGetValue(info.RoomCode, out var session))
        {
            return HubActionResult.Fail("Phòng BANG! không tồn tại.");
        }

        await session.Lock.WaitAsync();
        try
        {
            var result = command(session.State, info.PlayerId);
            if (!result.Success) return HubActionResult.Fail(result.Error ?? "Thao tác không hợp lệ.");

            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await _snapshotStore.SaveSnapshotAsync(session.State);
            await BroadcastStateLockedAsync(session);
            ScheduleBotIfNeededLocked(session);
            return HubActionResult.Success();
        }
        finally
        {
            session.Lock.Release();
        }
    }

    private void ScheduleBotIfNeededLocked(BangRoomSession session)
    {
        if (session.BotTaskScheduled || !BangBot.NeedsBotAction(session.State))
        {
            return;
        }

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
                    if (!BangBot.NeedsBotAction(session.State)) return;

                    var botResult = BangBot.ExecuteOneBotStep(_engine, session.State);
                    if (botResult is { Success: true })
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
                _logger.LogError(ex, "Error executing BANG! bot step for room {RoomCode}", session.State.RoomCode);
            }
        });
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

    private async Task<BangRoomSession?> GetOrLoadRoomAsync(string roomCode, CancellationToken ct = default)
    {
        if (_rooms.TryGetValue(roomCode, out var existing)) return existing;
        var loaded = await _snapshotStore.LoadSnapshotAsync(roomCode, ct);
        if (loaded is null) return null;
        return _rooms.GetOrAdd(roomCode, new BangRoomSession(loaded));
    }

    private async Task BroadcastStateLockedAsync(BangRoomSession session)
    {
        var tasks = new List<Task>();
        foreach (var (playerId, connIds) in session.PlayerConnections)
        {
            if (connIds.Count == 0) continue;
            var projected = BangStateProjector.ProjectFor(session.State, playerId);
            foreach (var connId in connIds)
            {
                tasks.Add(_hubContext.Clients.Client(connId).SendAsync("BangStateUpdated", projected));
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
