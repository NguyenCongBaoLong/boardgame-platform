using System.Collections.Concurrent;
using System.Security.Cryptography;
using BoardGame.Api.Contracts;
using BoardGame.Api.Hubs;
using BoardGame.Engine;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Services;

public sealed class SkullRoomManager
{
    private const string RoomCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private sealed class SkullRoomSession(SkullRoomState state)
    {
        public SkullRoomState State { get; } = state;
        public SemaphoreSlim Lock { get; } = new(1, 1);
        public Dictionary<string, string> ReconnectTokens { get; } = [];
        public Dictionary<string, HashSet<string>> PlayerConnections { get; } = [];
        public DateTimeOffset LastActivityUtc { get; set; } = DateTimeOffset.UtcNow;
        public bool BotTaskScheduled { get; set; }
    }

    private readonly IHubContext<SkullHub> _hubContext;
    private readonly ILogger<SkullRoomManager> _logger;

    private readonly ConcurrentDictionary<string, SkullRoomSession> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (string RoomCode, string PlayerId)> _connections = new();

    public SkullRoomManager(
        IHubContext<SkullHub> hubContext,
        ILogger<SkullRoomManager> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public Task<(RoomAuthResponse? Auth, string? Error)> CreateRoomAsync(
        string displayName,
        CancellationToken ct = default)
    {
        var trimmed = (displayName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return Task.FromResult<(RoomAuthResponse?, string?)>((null, "Vui lòng nhập tên hiển thị."));

        string roomCode;
        do
        {
            roomCode = GenerateRoomCode();
        } while (_rooms.ContainsKey(roomCode));

        var playerId = $"sk-{Guid.NewGuid():N}"[..10];
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

        var state = SkullEngine.CreateRoom(roomCode, playerId, trimmed);
        var session = new SkullRoomSession(state);
        session.ReconnectTokens[playerId] = token;
        _rooms[roomCode] = session;

        return Task.FromResult<(RoomAuthResponse?, string?)>(
            (new RoomAuthResponse(roomCode, playerId, token, state.Players[0].DisplayName), null));
    }

    public Task<PartyGameLaunchResult> CreateFromPartyAsync(
        IReadOnlyList<PartyMemberSeed> members,
        CancellationToken ct = default)
    {
        var host = members.FirstOrDefault(m => m.IsHost) ?? members.FirstOrDefault(m => !m.IsBot);
        if (host is null) return Task.FromResult(PartyGameLaunchResult.Fail("Cần ít nhất 1 chủ phòng."));

        string roomCode;
        do { roomCode = GenerateRoomCode(); } while (_rooms.ContainsKey(roomCode));

        var hostPlayerId = $"sk-{Guid.NewGuid():N}"[..10];
        var hostToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var state = SkullEngine.CreateRoom(roomCode, hostPlayerId, host.DisplayName);
        var session = new SkullRoomSession(state);
        session.ReconnectTokens[hostPlayerId] = hostToken;

        var creds = new Dictionary<string, PartyGameCredentials>
        {
            [host.PartyMemberId] = new(roomCode, hostPlayerId, hostToken, host.DisplayName)
        };

        foreach (var m in members)
        {
            if (m.PartyMemberId == host.PartyMemberId) continue;
            if (m.IsBot)
            {
                var r = SkullEngine.AddBot(state, hostPlayerId);
                if (!r.IsOk) return Task.FromResult(PartyGameLaunchResult.Fail(r.Error ?? "Không thể thêm máy."));
            }
            else
            {
                var pid = $"sk-{Guid.NewGuid():N}"[..10];
                var tk = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
                var r = SkullEngine.AddPlayer(state, pid, m.DisplayName);
                if (!r.IsOk) return Task.FromResult(PartyGameLaunchResult.Fail(r.Error ?? "Không thể thêm người chơi."));
                session.ReconnectTokens[pid] = tk;
                creds[m.PartyMemberId] = new(roomCode, pid, tk, m.DisplayName);
            }
        }

        var startRes = SkullEngine.StartGame(state, hostPlayerId);
        if (!startRes.IsOk) return Task.FromResult(PartyGameLaunchResult.Fail(startRes.Error ?? "Không thể bắt đầu Skull."));

        _rooms[roomCode] = session;
        return Task.FromResult(new PartyGameLaunchResult(true, roomCode, creds));
    }

    public async Task<(RoomAuthResponse? Auth, string? Error)> JoinRoomAsync(
        string roomCode,
        string displayName,
        CancellationToken ct = default)
    {
        var normalized = (roomCode ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalized))
            return (null, "Mã phòng không hợp lệ.");

        if (!_rooms.TryGetValue(normalized, out var session))
            return (null, $"Không tìm thấy phòng Skull {normalized}.");

        var trimmed = (displayName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return (null, "Vui lòng nhập tên hiển thị.");

        var playerId = $"sk-{Guid.NewGuid():N}"[..10];
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

        await session.Lock.WaitAsync(ct);
        try
        {
            var existing = session.State.Players.FirstOrDefault(p =>
                !p.IsBot &&
                string.Equals(p.DisplayName, trimmed, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                var hasActiveConn = session.PlayerConnections.TryGetValue(existing.Id, out var conns) && conns.Count > 0;
                if (!hasActiveConn || !existing.IsConnected)
                {
                    var savedToken = session.ReconnectTokens.TryGetValue(existing.Id, out var tk)
                        ? tk
                        : (session.ReconnectTokens[existing.Id] = token);
                    session.LastActivityUtc = DateTimeOffset.UtcNow;
                    return (new RoomAuthResponse(normalized, existing.Id, savedToken, existing.DisplayName), null);
                }
                if (session.State.Phase != SkullPhase.WaitingForPlayers)
                {
                    return (null, $"Người chơi '{existing.DisplayName}' vẫn đang trực tuyến trong phòng.");
                }
            }

            var result = SkullEngine.AddPlayer(session.State, playerId, trimmed);
            if (!result.IsOk)
            {
                var err = session.State.Phase != SkullPhase.WaitingForPlayers
                    ? "Ván đấu đã bắt đầu. Nếu bạn vừa bị thoát ra, hãy nhập đúng tên cũ để vào lại ghế của mình!"
                    : result.Error;
                return (null, err);
            }

            session.ReconnectTokens[playerId] = token;
            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await BroadcastStateLockedAsync(session);

            var joined = session.State.Players.First(p => p.Id == playerId);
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
        if (!_rooms.TryGetValue(normalized, out var session))
            return HubActionResult.Fail($"Không tìm thấy phòng Skull {normalized}.");

        await session.Lock.WaitAsync();
        try
        {
            var player = session.State.Players.FirstOrDefault(p => p.Id == playerId);
            if (player is null)
                return HubActionResult.Fail("Người chơi không tồn tại trong phòng.");

            if (!session.ReconnectTokens.TryGetValue(playerId, out var expectedToken) ||
                !string.Equals(expectedToken, reconnectToken, StringComparison.Ordinal))
            {
                return HubActionResult.Fail("Phiên kết nối không hợp lệ.");
            }

            if (!session.PlayerConnections.TryGetValue(playerId, out var connSet))
            {
                connSet = [];
                session.PlayerConnections[playerId] = connSet;
            }
            connSet.Add(connectionId);
            _connections[connectionId] = (normalized, playerId);

            player.IsConnected = true;
            session.LastActivityUtc = DateTimeOffset.UtcNow;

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
        if (!_connections.TryRemove(connectionId, out var info)) return;
        if (!_rooms.TryGetValue(info.RoomCode, out var session)) return;

        await session.Lock.WaitAsync();
        try
        {
            if (session.PlayerConnections.TryGetValue(info.PlayerId, out var connSet))
            {
                connSet.Remove(connectionId);
                if (connSet.Count == 0)
                {
                    var player = session.State.Players.FirstOrDefault(p => p.Id == info.PlayerId);
                    if (player is not null && !player.IsBot)
                        player.IsConnected = false;
                }
            }
            await BroadcastStateLockedAsync(session);
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task<HubActionResult> ExecuteCommandAsync(
        string connectionId,
        Func<SkullRoomState, string, SkullActionResult> command)
    {
        if (!_connections.TryGetValue(connectionId, out var info))
            return HubActionResult.Fail("Bạn chưa kết nối vào phòng Skull.");
        if (!_rooms.TryGetValue(info.RoomCode, out var session))
            return HubActionResult.Fail("Phòng Skull không còn tồn tại.");

        await session.Lock.WaitAsync();
        try
        {
            var result = command(session.State, info.PlayerId);
            if (!result.IsOk) return HubActionResult.Fail(result.Error ?? "Thao tác không hợp lệ.");

            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await BroadcastStateLockedAsync(session);
            ScheduleBotIfNeededLocked(session);
            return HubActionResult.Success();
        }
        finally
        {
            session.Lock.Release();
        }
    }

    private void ScheduleBotIfNeededLocked(SkullRoomSession session)
    {
        if (session.BotTaskScheduled) return;
        if (session.State.Phase is SkullPhase.WaitingForPlayers or SkullPhase.GameOver) return;
        if (!session.State.Players.Any(p => p.IsBot)) return;

        session.BotTaskScheduled = true;
        _ = RunBotsLoopAsync(session);
    }

    private async Task RunBotsLoopAsync(SkullRoomSession session)
    {
        try
        {
            while (true)
            {
                await Task.Delay(700);
                await session.Lock.WaitAsync();
                try
                {
                    if (session.State.Phase is SkullPhase.WaitingForPlayers or SkullPhase.GameOver)
                    {
                        session.BotTaskScheduled = false;
                        return;
                    }

                    var acted = SkullEngine.StepOneBotAction(session.State);
                    if (!acted)
                    {
                        session.BotTaskScheduled = false;
                        return;
                    }

                    session.LastActivityUtc = DateTimeOffset.UtcNow;
                    await BroadcastStateLockedAsync(session);
                }
                finally
                {
                    session.Lock.Release();
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Skull bot loop failed.");
            await session.Lock.WaitAsync();
            try
            {
                session.BotTaskScheduled = false;
            }
            finally
            {
                session.Lock.Release();
            }
        }
    }

    private async Task BroadcastStateLockedAsync(SkullRoomSession session)
    {
        foreach (var (playerId, connIds) in session.PlayerConnections)
        {
            if (connIds.Count == 0) continue;
            var view = SkullEngine.ToPlayerView(session.State, playerId);
            foreach (var connId in connIds)
            {
                await _hubContext.Clients.Client(connId).SendAsync("SkullStateUpdated", view);
            }
        }
    }

    public async Task<int> EvictIdleRoomsAsync(TimeSpan idleTimeout, CancellationToken ct = default)
    {
        var cutoff = DateTimeOffset.UtcNow - idleTimeout;
        var evicted = 0;
        foreach (var (code, session) in _rooms.ToArray())
        {
            ct.ThrowIfCancellationRequested();
            if (session.LastActivityUtc > cutoff) continue;
            await session.Lock.WaitAsync(ct);
            try
            {
                if (session.LastActivityUtc <= cutoff && session.PlayerConnections.Values.All(s => s.Count == 0))
                {
                    if (_rooms.TryRemove(code, out _)) evicted++;
                }
            }
            finally { session.Lock.Release(); }
        }
        return evicted;
    }

    private static string GenerateRoomCode()
    {
        Span<char> chars = stackalloc char[5];
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = RoomCodeAlphabet[RandomNumberGenerator.GetInt32(RoomCodeAlphabet.Length)];
        }
        return new string(chars);
    }
}
