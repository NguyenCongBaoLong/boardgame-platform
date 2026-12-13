using System.Collections.Concurrent;
using System.Security.Cryptography;
using BoardGame.Api.Contracts;
using BoardGame.Api.Hubs;
using BoardGame.Engine;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Services;

public sealed class RaptorRoomManager
{
    private const string RoomCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private sealed class RaptorRoomSession(RaptorRoomState state)
    {
        public RaptorRoomState State { get; } = state;
        public SemaphoreSlim Lock { get; } = new(1, 1);
        public Dictionary<string, string> ReconnectTokens { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, HashSet<string>> PlayerConnections { get; } = new(StringComparer.Ordinal);
        public DateTimeOffset LastActivityUtc { get; set; } = DateTimeOffset.UtcNow;
        public int BotLoopRunning;
    }

    private readonly IHubContext<RaptorHub> _hubContext;
    private readonly ConcurrentDictionary<string, RaptorRoomSession> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (string RoomCode, string PlayerId)> _connections = new(StringComparer.Ordinal);

    public RaptorRoomManager(IHubContext<RaptorHub> hubContext) => _hubContext = hubContext;

    public Task<PartyGameLaunchResult> CreateFromPartyAsync(IReadOnlyList<PartyMemberSeed> members, CancellationToken ct = default)
    {
        var host = members.FirstOrDefault(m => m.IsHost) ?? members.FirstOrDefault(m => !m.IsBot);
        if (host is null) return Task.FromResult(PartyGameLaunchResult.Fail("Cần ít nhất 1 chủ phòng."));

        string roomCode;
        do { roomCode = GenerateRoomCode(); } while (_rooms.ContainsKey(roomCode));

        var hostPlayerId = $"rp-{Guid.NewGuid():N}"[..10];
        var hostToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var state = RaptorEngine.CreateRoom(roomCode, hostPlayerId, host.DisplayName);
        var session = new RaptorRoomSession(state);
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
                var r = RaptorEngine.AddBot(state, hostPlayerId);
                if (!r.IsOk) return Task.FromResult(PartyGameLaunchResult.Fail(r.Error ?? "Không thể thêm máy."));
            }
            else
            {
                var pid = $"rp-{Guid.NewGuid():N}"[..10];
                var tk = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
                var r = RaptorEngine.AddPlayer(state, pid, m.DisplayName);
                if (!r.IsOk) return Task.FromResult(PartyGameLaunchResult.Fail(r.Error ?? "Không thể thêm người chơi."));
                session.ReconnectTokens[pid] = tk;
                creds[m.PartyMemberId] = new(roomCode, pid, tk, m.DisplayName);
            }
        }

        var startRes = RaptorEngine.StartGame(state, hostPlayerId);
        if (!startRes.IsOk) return Task.FromResult(PartyGameLaunchResult.Fail(startRes.Error ?? "Không thể bắt đầu Raptor."));

        _rooms[roomCode] = session;
        return Task.FromResult(new PartyGameLaunchResult(true, roomCode, creds));
    }

    public async Task<HubActionResult> ConnectPlayerAsync(string connectionId, string roomCode, string playerId, string reconnectToken)
    {
        var normalized = (roomCode ?? string.Empty).Trim().ToUpperInvariant();
        if (!_rooms.TryGetValue(normalized, out var session))
            return HubActionResult.Fail($"Không tìm thấy phòng Raptor {normalized}.");

        await session.Lock.WaitAsync();
        try
        {
            var player = session.State.Players.FirstOrDefault(p => p.Id == playerId && !p.IsBot);
            if (player is null) return HubActionResult.Fail("Bạn không có trong phòng này.");
            if (!session.ReconnectTokens.TryGetValue(playerId, out var expected) ||
                !string.Equals(expected, reconnectToken, StringComparison.Ordinal))
                return HubActionResult.Fail("Phiên kết nối không hợp lệ.");

            if (!session.PlayerConnections.TryGetValue(playerId, out var set))
            {
                set = [];
                session.PlayerConnections[playerId] = set;
            }
            set.Add(connectionId);
            _connections[connectionId] = (normalized, playerId);
            player.IsConnected = true;
            session.LastActivityUtc = DateTimeOffset.UtcNow;

            await BroadcastStateLockedAsync(session);
            TriggerBotLoopIfNeeded(normalized, session);
            return HubActionResult.Success();
        }
        finally { session.Lock.Release(); }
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
                    var p = session.State.Players.FirstOrDefault(x => x.Id == info.PlayerId);
                    if (p is not null) p.IsConnected = false;
                }
            }
            await BroadcastStateLockedAsync(session);
        }
        finally { session.Lock.Release(); }
    }

    public async Task<HubActionResult> ExecuteCommandAsync(string connectionId, Func<RaptorRoomState, string, RaptorActionResult> command)
    {
        if (!_connections.TryGetValue(connectionId, out var info))
            return HubActionResult.Fail("Chưa kết nối tới phòng Raptor.");
        if (!_rooms.TryGetValue(info.RoomCode, out var session))
            return HubActionResult.Fail("Phòng không tồn tại.");

        await session.Lock.WaitAsync();
        try
        {
            var res = command(session.State, info.PlayerId);
            if (!res.IsOk) return HubActionResult.Fail(res.Error ?? "Thao tác không hợp lệ.");

            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await BroadcastStateLockedAsync(session);
            TriggerBotLoopIfNeeded(info.RoomCode, session);
            return HubActionResult.Success();
        }
        finally { session.Lock.Release(); }
    }

    private void TriggerBotLoopIfNeeded(string roomCode, RaptorRoomSession session)
    {
        if (Interlocked.CompareExchange(ref session.BotLoopRunning, 1, 0) != 0) return;
        _ = Task.Run(async () =>
        {
            try
            {
                for (var guard = 0; guard < 12; guard++)
                {
                    await Task.Delay(550);
                    await session.Lock.WaitAsync();
                    try
                    {
                        if (!_rooms.ContainsKey(roomCode)) return;
                        if (!RaptorEngine.StepOneBotAction(session.State)) return;
                        session.LastActivityUtc = DateTimeOffset.UtcNow;
                        await BroadcastStateLockedAsync(session);
                    }
                    finally { session.Lock.Release(); }
                }
            }
            finally { Volatile.Write(ref session.BotLoopRunning, 0); }
        });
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

    private async Task BroadcastStateLockedAsync(RaptorRoomSession session)
    {
        foreach (var (pid, connIds) in session.PlayerConnections)
        {
            if (connIds.Count == 0) continue;
            var view = RaptorEngine.ToPlayerView(session.State, pid);
            foreach (var cid in connIds)
            {
                await _hubContext.Clients.Client(cid).SendAsync("RaptorStateUpdated", view);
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
