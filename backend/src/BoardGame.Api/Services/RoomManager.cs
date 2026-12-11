using System.Collections.Concurrent;
using System.Security.Cryptography;
using BoardGame.Api.Contracts;
using BoardGame.Api.Hubs;
using BoardGame.Api.Persistence;
using BoardGame.Engine;
using BoardGame.Engine.Models;
using BoardGame.Engine.Projection;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Services;

public sealed class RoomManager
{
    private const string RoomCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private sealed class RoomSession(GameState state)
    {
        public GameState State { get; } = state;
        public SemaphoreSlim Lock { get; } = new(1, 1);
        public Dictionary<string, HashSet<string>> PlayerConnections { get; } = [];
        public CancellationTokenSource? ReactionTimerCts { get; set; }
        public DateTimeOffset LastActivityUtc { get; set; } = DateTimeOffset.UtcNow;
        public bool BotTaskScheduled { get; set; }
    }

    private readonly ExplodingKittensEngine _engine;
    private readonly IRandomProvider _random;
    private readonly IRoomSnapshotStore _snapshotStore;
    private readonly IHubContext<GameHub> _hubContext;
    private readonly ILogger<RoomManager> _logger;

    private readonly ConcurrentDictionary<string, RoomSession> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (string RoomCode, string PlayerId)> _connections = new();

    public RoomManager(
        ExplodingKittensEngine engine,
        IRandomProvider random,
        IRoomSnapshotStore snapshotStore,
        IHubContext<GameHub> hubContext,
        ILogger<RoomManager> logger)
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
        var trimmedName = (displayName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            return (null, "Vui lòng nhập tên hiển thị.");
        }

        string roomCode;
        do
        {
            roomCode = GenerateRoomCode();
        } while (_rooms.ContainsKey(roomCode));

        var playerId = $"p-{Guid.NewGuid():N}"[..10];
        var reconnectToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

        var state = _engine.CreateRoom(roomCode, playerId, trimmedName, reconnectToken);
        var session = new RoomSession(state);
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

        var hostPlayerId = $"p-{Guid.NewGuid():N}"[..10];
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
                var pid = $"p-{Guid.NewGuid():N}"[..10];
                var tk = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
                var r = _engine.JoinRoom(state, pid, m.DisplayName, tk);
                if (!r.Success) return PartyGameLaunchResult.Fail(r.Error ?? "Không thể thêm người chơi.");
                creds[m.PartyMemberId] = new(roomCode, pid, tk, m.DisplayName);
            }
        }

        var startRes = _engine.StartGame(state, hostPlayerId, enabledExpansions);
        if (!startRes.Success) return PartyGameLaunchResult.Fail(startRes.Error ?? "Không thể bắt đầu Mèo Nổ.");

        var session = new RoomSession(state);
        _rooms[roomCode] = session;
        await _snapshotStore.SaveSnapshotAsync(state, ct);
        return new PartyGameLaunchResult(true, roomCode, creds);
    }

    public async Task<(RoomAuthResponse? Auth, string? Error)> JoinRoomAsync(
        string roomCode,
        string displayName,
        CancellationToken ct = default)
    {
        var normalizedCode = (roomCode ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalizedCode))
        {
            return (null, "Mã phòng không hợp lệ.");
        }

        var session = await GetOrLoadRoomAsync(normalizedCode, ct);
        if (session is null)
        {
            return (null, $"Không tìm thấy phòng {normalizedCode}.");
        }

        var playerId = $"p-{Guid.NewGuid():N}"[..10];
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
                    return (new RoomAuthResponse(normalizedCode, existing.PlayerId, existing.ReconnectToken, existing.DisplayName), null);
                }
                if (session.State.Phase != GamePhase.WaitingForPlayers)
                {
                    return (null, $"Người chơi '{existing.DisplayName}' vẫn đang trực tuyến trong phòng.");
                }
            }

            var result = _engine.JoinRoom(session.State, playerId, trimmedName, reconnectToken);
            if (!result.Success)
            {
                var err = session.State.Phase != GamePhase.WaitingForPlayers
                    ? "Ván đấu đã bắt đầu. Nếu bạn vừa bị thoát ra, hãy nhập đúng tên cũ để vào lại ghế của mình!"
                    : result.Error;
                return (null, err);
            }

            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await _snapshotStore.SaveSnapshotAsync(session.State, ct);
            await BroadcastStateLockedAsync(session);

            var joinedPlayer = session.State.Players.First(p => p.PlayerId == playerId);
            return (new RoomAuthResponse(normalizedCode, playerId, reconnectToken, joinedPlayer.DisplayName), null);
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
        var normalizedCode = (roomCode ?? string.Empty).Trim().ToUpperInvariant();
        var session = await GetOrLoadRoomAsync(normalizedCode);
        if (session is null)
        {
            return HubActionResult.Fail($"Không tìm thấy phòng {normalizedCode}.");
        }

        await session.Lock.WaitAsync();
        try
        {
            var player = session.State.Players.FirstOrDefault(p => p.PlayerId == playerId);
            if (player is null || !string.Equals(player.ReconnectToken, reconnectToken, StringComparison.Ordinal))
            {
                return HubActionResult.Fail("Phiên đăng nhập phòng không hợp lệ hoặc đã hết hạn.");
            }

            if (!session.PlayerConnections.TryGetValue(playerId, out var connSet))
            {
                connSet = [];
                session.PlayerConnections[playerId] = connSet;
            }

            connSet.Add(connectionId);
            _connections[connectionId] = (normalizedCode, playerId);
            session.LastActivityUtc = DateTimeOffset.UtcNow;

            // Connection presence is transient; no need to write a DB snapshot solely for online/offline toggles.
            _engine.SetConnectionStatus(session.State, playerId, true);

            // If room was recovered from DB while in ReactionWindowNope, ensure timer is running
            if (session.State.Phase == GamePhase.ReactionWindowNope && session.ReactionTimerCts is null)
            {
                ScheduleReactionTimerLocked(session);
            }

            await BroadcastStateLockedAsync(session);
            ScheduleBotIfNeededLocked(session);
            return HubActionResult.Success();
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task DisconnectPlayerAsync(string connectionId)
    {
        if (!_connections.TryRemove(connectionId, out var info))
        {
            return;
        }

        if (!_rooms.TryGetValue(info.RoomCode, out var session))
        {
            return;
        }

        await session.Lock.WaitAsync();
        try
        {
            if (session.PlayerConnections.TryGetValue(info.PlayerId, out var connSet))
            {
                connSet.Remove(connectionId);
                if (connSet.Count == 0)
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
        Func<GameState, string, EngineResult> command)
    {
        if (!_connections.TryGetValue(connectionId, out var info))
        {
            return HubActionResult.Fail("Bạn chưa kết nối vào phòng chơi nào.");
        }

        if (!_rooms.TryGetValue(info.RoomCode, out var session))
        {
            return HubActionResult.Fail("Phòng chơi không tồn tại.");
        }

        await session.Lock.WaitAsync();
        try
        {
            var result = command(session.State, info.PlayerId);
            if (!result.Success)
            {
                return HubActionResult.Fail(result.Error ?? "Hành động không hợp lệ.");
            }

            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await _snapshotStore.SaveSnapshotAsync(session.State);

            if (result.CancelReactionTimer)
            {
                CancelReactionTimerLocked(session);
            }
            else if (result.StartOrResetReactionTimer)
            {
                ScheduleReactionTimerLocked(session);
            }

            await BroadcastStateLockedAsync(session);
            ScheduleBotIfNeededLocked(session);
            return HubActionResult.Success();
        }
        finally
        {
            session.Lock.Release();
        }
    }

    private void ScheduleBotIfNeededLocked(RoomSession session)
    {
        if (session.BotTaskScheduled || !ExplodingKittensBot.NeedsBotAction(session.State))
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
                    if (!ExplodingKittensBot.NeedsBotAction(session.State)) return;

                    var botResult = ExplodingKittensBot.ExecuteOneBotStep(_engine, session.State, _random);
                    if (botResult is { Success: true })
                    {
                        session.LastActivityUtc = DateTimeOffset.UtcNow;
                        await _snapshotStore.SaveSnapshotAsync(session.State);

                        if (botResult.CancelReactionTimer)
                        {
                            CancelReactionTimerLocked(session);
                        }
                        else if (botResult.StartOrResetReactionTimer)
                        {
                            ScheduleReactionTimerLocked(session);
                        }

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
                _logger.LogError(ex, "Error executing Exploding Kittens bot turn for room {RoomCode}", session.State.RoomCode);
            }
        });
    }

    public async Task<int> EvictIdleRoomsAsync(TimeSpan idleTimeout, CancellationToken ct = default)
    {
        var cutoff = DateTimeOffset.UtcNow - idleTimeout;
        var evictedCount = 0;

        foreach (var (roomCode, session) in _rooms)
        {
            if (ct.IsCancellationRequested) break;
            if (session.LastActivityUtc > cutoff) continue;

            if (!await session.Lock.WaitAsync(0, ct))
            {
                continue;
            }

            try
            {
                var hasActiveConnections = session.PlayerConnections.Values.Any(set => set.Count > 0);
                if (!hasActiveConnections && session.LastActivityUtc <= cutoff)
                {
                    CancelReactionTimerLocked(session);
                    if (_rooms.TryRemove(roomCode, out _))
                    {
                        evictedCount++;
                    }
                }
            }
            finally
            {
                session.Lock.Release();
            }
        }

        return evictedCount;
    }

    private async Task<RoomSession?> GetOrLoadRoomAsync(string roomCode, CancellationToken ct = default)
    {
        if (_rooms.TryGetValue(roomCode, out var existing))
        {
            return existing;
        }

        var loaded = await _snapshotStore.LoadSnapshotAsync(roomCode, ct);
        if (loaded is null)
        {
            return null;
        }

        var session = new RoomSession(loaded);
        return _rooms.GetOrAdd(roomCode, session);
    }

    private void ScheduleReactionTimerLocked(RoomSession session)
    {
        CancelReactionTimerLocked(session);

        var expectedVersion = session.State.StateVersion;
        var cts = new CancellationTokenSource();
        session.ReactionTimerCts = cts;

        var delay = ExplodingKittensEngine.ReactionWindowDuration;
        if (session.State.PendingAction?.ReactionDeadlineUtc is { } deadline)
        {
            var remaining = deadline - DateTimeOffset.UtcNow;
            delay = remaining > TimeSpan.Zero ? remaining : TimeSpan.FromMilliseconds(50);
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delay, cts.Token);
                await session.Lock.WaitAsync(cts.Token);
                try
                {
                    if (cts.IsCancellationRequested ||
                        session.State.StateVersion != expectedVersion ||
                        session.State.Phase != GamePhase.ReactionWindowNope)
                    {
                        return;
                    }

                    var resolveResult = _engine.ResolveReactionWindow(session.State);
                    if (resolveResult.Success)
                    {
                        session.ReactionTimerCts = null;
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
            catch (OperationCanceledException)
            {
                // Expected when another Nope resets the timer or all players pass early.
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error resolving Nope reaction timer for room {RoomCode}", session.State.RoomCode);
            }
        });
    }

    private static void CancelReactionTimerLocked(RoomSession session)
    {
        if (session.ReactionTimerCts is not null)
        {
            session.ReactionTimerCts.Cancel();
            session.ReactionTimerCts.Dispose();
            session.ReactionTimerCts = null;
        }
    }

    private async Task BroadcastStateLockedAsync(RoomSession session)
    {
        var tasks = new List<Task>();
        foreach (var (playerId, connectionIds) in session.PlayerConnections)
        {
            if (connectionIds.Count == 0)
            {
                continue;
            }

            var projected = GameStateProjector.ProjectFor(session.State, playerId);
            foreach (var connId in connectionIds)
            {
                tasks.Add(_hubContext.Clients.Client(connId).SendAsync("StateUpdated", projected));
            }
        }

        if (tasks.Count > 0)
        {
            await Task.WhenAll(tasks);
        }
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
