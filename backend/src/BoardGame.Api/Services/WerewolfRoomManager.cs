using System.Collections.Concurrent;
using System.Security.Cryptography;
using BoardGame.Api.Contracts;
using BoardGame.Api.Hubs;
using BoardGame.Engine;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Services;

public sealed class WerewolfRoomManager
{
    private const string RoomCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private sealed class WerewolfRoomSession(WerewolfRoomState state)
    {
        public WerewolfRoomState State { get; } = state;
        public SemaphoreSlim Lock { get; } = new(1, 1);
        public Dictionary<string, string> ReconnectTokens { get; } = [];
        public Dictionary<string, HashSet<string>> PlayerConnections { get; } = [];
        public DateTimeOffset LastActivityUtc { get; set; } = DateTimeOffset.UtcNow;
        public bool BotTaskScheduled { get; set; }
    }

    private readonly IHubContext<WerewolfHub> _hubContext;
    private readonly ILogger<WerewolfRoomManager> _logger;

    private readonly ConcurrentDictionary<string, WerewolfRoomSession> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (string RoomCode, string PlayerId)> _connections = new();

    public WerewolfRoomManager(
        IHubContext<WerewolfHub> hubContext,
        ILogger<WerewolfRoomManager> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public Task<PartyGameLaunchResult> CreateFromPartyAsync(
        IReadOnlyList<PartyMemberSeed> members,
        IReadOnlyList<WerewolfRole>? customRoles = null,
        CancellationToken ct = default)
    {
        var host = members.FirstOrDefault(m => m.IsHost) ?? members.FirstOrDefault(m => !m.IsBot);
        if (host is null) return Task.FromResult(PartyGameLaunchResult.Fail("Cần ít nhất 1 chủ phòng."));

        string roomCode;
        do { roomCode = GenerateRoomCode(); } while (_rooms.ContainsKey(roomCode));

        var hostPlayerId = $"ww-{Guid.NewGuid():N}"[..10];
        var hostToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var state = WerewolfEngine.CreateRoom(roomCode, hostPlayerId, host.DisplayName);
        var session = new WerewolfRoomSession(state);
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
                var r = WerewolfEngine.AddBot(state, hostPlayerId);
                if (!r.IsOk) return Task.FromResult(PartyGameLaunchResult.Fail(r.Error ?? "Không thể thêm máy."));
            }
            else
            {
                var pid = $"ww-{Guid.NewGuid():N}"[..10];
                var tk = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
                var r = WerewolfEngine.AddPlayer(state, pid, m.DisplayName);
                if (!r.IsOk) return Task.FromResult(PartyGameLaunchResult.Fail(r.Error ?? "Không thể thêm người chơi."));
                session.ReconnectTokens[pid] = tk;
                creds[m.PartyMemberId] = new(roomCode, pid, tk, m.DisplayName);
            }
        }

        var startRes = WerewolfEngine.StartGame(state, hostPlayerId, customRoles);
        if (!startRes.IsOk) return Task.FromResult(PartyGameLaunchResult.Fail(startRes.Error ?? "Không thể bắt đầu Ma Sói."));

        _rooms[roomCode] = session;
        return Task.FromResult(new PartyGameLaunchResult(true, roomCode, creds));
    }

    public async Task<HubActionResult> ConnectPlayerAsync(
        string connectionId,
        string roomCode,
        string playerId,
        string reconnectToken)
    {
        var normalized = (roomCode ?? string.Empty).Trim().ToUpperInvariant();
        if (!_rooms.TryGetValue(normalized, out var session))
            return HubActionResult.Fail($"Không tìm thấy phòng Ma Sói {normalized}.");

        await session.Lock.WaitAsync();
        try
        {
            var player = session.State.Players.FirstOrDefault(p => p.Id == playerId);
            if (player is null) return HubActionResult.Fail("Người chơi không tồn tại trong phòng.");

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
                    if (player is not null && !player.IsBot) player.IsConnected = false;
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
        Func<WerewolfRoomState, string, WerewolfActionResult> command)
    {
        if (!_connections.TryGetValue(connectionId, out var info))
            return HubActionResult.Fail("Bạn chưa kết nối vào phòng Ma Sói.");
        if (!_rooms.TryGetValue(info.RoomCode, out var session))
            return HubActionResult.Fail("Phòng Ma Sói không còn tồn tại.");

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

    private void ScheduleBotIfNeededLocked(WerewolfRoomSession session)
    {
        if (session.BotTaskScheduled) return;
        if (session.State.Phase is WerewolfPhase.WaitingForPlayers or WerewolfPhase.GameOver) return;
        if (!session.State.Players.Any(p => p.IsBot)) return;

        session.BotTaskScheduled = true;
        _ = RunBotsLoopAsync(session);
    }

    private async Task RunBotsLoopAsync(WerewolfRoomSession session)
    {
        try
        {
            while (true)
            {
                await Task.Delay(700);
                await session.Lock.WaitAsync();
                try
                {
                    if (session.State.Phase is WerewolfPhase.WaitingForPlayers or WerewolfPhase.GameOver)
                    {
                        session.BotTaskScheduled = false;
                        return;
                    }

                    var acted = WerewolfEngine.StepOneBotAction(session.State);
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
            _logger.LogWarning(ex, "Werewolf bot loop failed.");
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

    private async Task BroadcastStateLockedAsync(WerewolfRoomSession session)
    {
        foreach (var (playerId, connIds) in session.PlayerConnections)
        {
            if (connIds.Count == 0) continue;
            var view = WerewolfEngine.ToPlayerView(session.State, playerId);
            foreach (var connId in connIds)
            {
                await _hubContext.Clients.Client(connId).SendAsync("WerewolfStateUpdated", view);
            }
        }
    }

    private static string GenerateRoomCode()
    {
        Span<char> chars = stackalloc char[5];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = RoomCodeAlphabet[RandomNumberGenerator.GetInt32(RoomCodeAlphabet.Length)];
        return new string(chars);
    }
}
