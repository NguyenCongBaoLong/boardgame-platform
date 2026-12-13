using System.Collections.Concurrent;
using System.Security.Cryptography;
using BoardGame.Api.Contracts;
using BoardGame.Api.Hubs;
using BoardGame.Engine;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Services;

public sealed record PartyMemberViewDto(
    string Id,
    string DisplayName,
    bool IsHost,
    bool IsBot,
    bool IsConnected);

public sealed record PartyActiveGameDto(
    string GameType,
    string GameRoomCode,
    string GamePlayerId,
    string GameReconnectToken,
    string DisplayName);

public sealed record PartyRoomViewDto(
    string RoomCode,
    string ViewerMemberId,
    bool IsHost,
    string SelectedGame,
    IReadOnlyList<string> EnabledExpansions,
    IReadOnlyList<string> WerewolfRoles,
    IReadOnlyList<PartyMemberViewDto> Members,
    PartyActiveGameDto? ActiveGame);

public sealed class PartyRoomManager
{
    private const string RoomCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private static readonly Dictionary<string, (int Min, int Max, string DisplayName)> GameLimits = new(StringComparer.OrdinalIgnoreCase)
    {
        ["exploding-kittens"] = (2, 5, "Exploding Kittens (Mèo Nổ)"),
        ["bang"] = (4, 7, "BANG!"),
        ["uno"] = (2, 8, "UNO!"),
        ["ninja"] = (4, 11, "Night of the Ninja"),
        ["nana"] = (3, 6, "Nana (Trio)"),
        ["avalon"] = (5, 10, "Avalon"),
        ["splendor"] = (2, 4, "Splendor"),
        ["skull"] = (3, 6, "Skull"),
        ["side-effects"] = (2, 8, "Side Effects"),
        ["werewolf"] = (5, 16, "Ma Sói (Werewolf)"),
        ["raptor"] = (2, 2, "Raptor"),
        ["seven-ronin"] = (2, 2, "7 Ronin"),
        ["mr-jack"] = (2, 2, "Mr. Jack in New York"),
        ["catan"] = (3, 4, "Catan")
    };

    private sealed class PartyMember
    {
        public string Id { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public bool IsHost { get; set; }
        public bool IsBot { get; set; }
        public bool IsConnected { get; set; } = true;
        public string ReconnectToken { get; set; } = string.Empty;
    }

    private sealed class PartyRoomSession(string roomCode)
    {
        public string RoomCode { get; } = roomCode;
        public SemaphoreSlim Lock { get; } = new(1, 1);
        public List<PartyMember> Members { get; } = [];
        public string SelectedGame { get; set; } = "exploding-kittens";
        public HashSet<string> EnabledExpansions { get; } = [];
        public List<WerewolfRole> WerewolfRoles { get; set; } = [];
        public string? ActiveGameType { get; set; }
        public Dictionary<string, PartyGameCredentials> ActiveCredentials { get; set; } = [];
        public Dictionary<string, HashSet<string>> MemberConnections { get; } = [];
        public DateTimeOffset LastActivityUtc { get; set; } = DateTimeOffset.UtcNow;
    }

    private readonly IHubContext<PartyHub> _hubContext;
    private readonly RoomManager _ekManager;
    private readonly BangRoomManager _bangManager;
    private readonly UnoRoomManager _unoManager;
    private readonly NinjaRoomManager _ninjaManager;
    private readonly NanaRoomManager _nanaManager;
    private readonly AvalonRoomManager _avalonManager;
    private readonly SplendorRoomManager _splendorManager;
    private readonly SkullRoomManager _skullManager;
    private readonly SideEffectsRoomManager _sideEffectsManager;
    private readonly WerewolfRoomManager _werewolfManager;
    private readonly RaptorRoomManager _raptorManager;
    private readonly SevenRoninRoomManager _sevenRoninManager;
    private readonly MrJackRoomManager _mrJackManager;
    private readonly CatanRoomManager _catanManager;

    private readonly ConcurrentDictionary<string, PartyRoomSession> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (string RoomCode, string MemberId)> _connections = new();

    public PartyRoomManager(
        IHubContext<PartyHub> hubContext,
        RoomManager ekManager,
        BangRoomManager bangManager,
        UnoRoomManager unoManager,
        NinjaRoomManager ninjaManager,
        NanaRoomManager nanaManager,
        AvalonRoomManager avalonManager,
        SplendorRoomManager splendorManager,
        SkullRoomManager skullManager,
        SideEffectsRoomManager sideEffectsManager,
        WerewolfRoomManager werewolfManager,
        RaptorRoomManager raptorManager,
        SevenRoninRoomManager sevenRoninManager,
        MrJackRoomManager mrJackManager,
        CatanRoomManager catanManager)
    {
        _hubContext = hubContext;
        _ekManager = ekManager;
        _bangManager = bangManager;
        _unoManager = unoManager;
        _ninjaManager = ninjaManager;
        _nanaManager = nanaManager;
        _avalonManager = avalonManager;
        _splendorManager = splendorManager;
        _skullManager = skullManager;
        _sideEffectsManager = sideEffectsManager;
        _werewolfManager = werewolfManager;
        _raptorManager = raptorManager;
        _sevenRoninManager = sevenRoninManager;
        _mrJackManager = mrJackManager;
        _catanManager = catanManager;
    }

    public Task<(RoomAuthResponse? Auth, string? Error)> CreateRoomAsync(string displayName)
    {
        var trimmed = (displayName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return Task.FromResult<(RoomAuthResponse?, string?)>((null, "Vui lòng nhập tên hiển thị."));
        if (trimmed.Length > 24) trimmed = trimmed[..24];

        string roomCode;
        do { roomCode = GenerateRoomCode(); } while (_rooms.ContainsKey(roomCode));

        var memberId = $"pt-{Guid.NewGuid():N}"[..10];
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

        var session = new PartyRoomSession(roomCode);
        session.Members.Add(new PartyMember
        {
            Id = memberId,
            DisplayName = trimmed,
            IsHost = true,
            IsBot = false,
            IsConnected = true,
            ReconnectToken = token
        });

        _rooms[roomCode] = session;
        return Task.FromResult<(RoomAuthResponse?, string?)>(
            (new RoomAuthResponse(roomCode, memberId, token, trimmed), null));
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
            return (null, $"Không tìm thấy phòng {normalized}. Hãy kiểm tra lại mã phòng!");

        var trimmed = (displayName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return (null, "Vui lòng nhập tên hiển thị.");
        if (trimmed.Length > 24) trimmed = trimmed[..24];

        await session.Lock.WaitAsync(ct);
        try
        {
            // Reclaim seat if a disconnected human member re-enters with the same name (even mid-game!)
            var existing = session.Members.FirstOrDefault(m =>
                !m.IsBot &&
                string.Equals(m.DisplayName, trimmed, StringComparison.OrdinalIgnoreCase));

            if (existing is not null)
            {
                var hasActiveConn = session.MemberConnections.TryGetValue(existing.Id, out var conns) && conns.Count > 0;
                if (!hasActiveConn || !existing.IsConnected)
                {
                    session.LastActivityUtc = DateTimeOffset.UtcNow;
                    return (new RoomAuthResponse(normalized, existing.Id, existing.ReconnectToken, existing.DisplayName), null);
                }

                return (null, $"Tên '{existing.DisplayName}' đang có người sử dụng trong phòng.");
            }

            if (!string.IsNullOrEmpty(session.ActiveGameType))
            {
                return (null, "Phòng đang trong ván đấu! Nếu bạn vừa bị thoát ra, hãy nhập đúng tên cũ để vào lại ghế của mình.");
            }

            if (session.Members.Count >= 16)
            {
                return (null, "Phòng đã đạt tối đa 16 người chơi.");
            }

            var memberId = $"pt-{Guid.NewGuid():N}"[..10];
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            session.Members.Add(new PartyMember
            {
                Id = memberId,
                DisplayName = trimmed,
                IsHost = false,
                IsBot = false,
                IsConnected = true,
                ReconnectToken = token
            });

            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await BroadcastStateLockedAsync(session);
            return (new RoomAuthResponse(normalized, memberId, token, trimmed), null);
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task<HubActionResult> ConnectMemberAsync(
        string connectionId,
        string roomCode,
        string memberId,
        string reconnectToken)
    {
        var normalized = (roomCode ?? string.Empty).Trim().ToUpperInvariant();
        if (!_rooms.TryGetValue(normalized, out var session))
            return HubActionResult.Fail($"Không tìm thấy phòng {normalized}.");

        await session.Lock.WaitAsync();
        try
        {
            var member = session.Members.FirstOrDefault(m => m.Id == memberId && !m.IsBot);
            if (member is null)
                return HubActionResult.Fail("Bạn không có trong danh sách phòng này.");
            if (!string.Equals(member.ReconnectToken, reconnectToken, StringComparison.Ordinal))
                return HubActionResult.Fail("Phiên kết nối không hợp lệ.");

            if (!session.MemberConnections.TryGetValue(memberId, out var set))
            {
                set = [];
                session.MemberConnections[memberId] = set;
            }
            set.Add(connectionId);
            _connections[connectionId] = (normalized, memberId);

            member.IsConnected = true;
            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await BroadcastStateLockedAsync(session);
            return HubActionResult.Success();
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task<HubActionResult> LeaveMemberAsync(string connectionId)
    {
        if (!_connections.TryRemove(connectionId, out var info))
            return HubActionResult.Success();
        if (!_rooms.TryGetValue(info.RoomCode, out var session))
            return HubActionResult.Success();

        await session.Lock.WaitAsync();
        try
        {
            if (session.MemberConnections.Remove(info.MemberId, out var conns))
            {
                foreach (var cid in conns)
                {
                    _connections.TryRemove(cid, out _);
                }
            }

            var leaving = session.Members.FirstOrDefault(m => m.Id == info.MemberId);
            if (leaving is null)
                return HubActionResult.Success();

            var wasHost = leaving.IsHost;
            session.Members.Remove(leaving);
            session.ActiveCredentials.Remove(info.MemberId);
            session.LastActivityUtc = DateTimeOffset.UtcNow;

            var remainingHumans = session.Members.Where(m => !m.IsBot).ToList();
            if (remainingHumans.Count == 0)
            {
                _rooms.TryRemove(info.RoomCode, out _);
                return HubActionResult.Success();
            }

            if (wasHost)
            {
                var nextHost = remainingHumans.FirstOrDefault(m => m.IsConnected) ?? remainingHumans[0];
                nextHost.IsHost = true;
            }

            await BroadcastStateLockedAsync(session);
            return HubActionResult.Success();
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task<bool> LeaveMemberByTokenAsync(string roomCode, string memberId, string reconnectToken)
    {
        var normalized = (roomCode ?? string.Empty).Trim().ToUpperInvariant();
        if (!_rooms.TryGetValue(normalized, out var session)) return true;

        await session.Lock.WaitAsync();
        try
        {
            var leaving = session.Members.FirstOrDefault(m => m.Id == memberId && !m.IsBot);
            if (leaving is null) return true;
            if (!string.Equals(leaving.ReconnectToken, reconnectToken, StringComparison.Ordinal))
                return false;

            if (session.MemberConnections.Remove(memberId, out var conns))
            {
                foreach (var cid in conns)
                {
                    _connections.TryRemove(cid, out _);
                }
            }

            var wasHost = leaving.IsHost;
            session.Members.Remove(leaving);
            session.ActiveCredentials.Remove(memberId);
            session.LastActivityUtc = DateTimeOffset.UtcNow;

            var remainingHumans = session.Members.Where(m => !m.IsBot).ToList();
            if (remainingHumans.Count == 0)
            {
                _rooms.TryRemove(normalized, out _);
                return true;
            }

            if (wasHost)
            {
                var nextHost = remainingHumans.FirstOrDefault(m => m.IsConnected) ?? remainingHumans[0];
                nextHost.IsHost = true;
            }

            await BroadcastStateLockedAsync(session);
            return true;
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task<HubActionResult> KickMemberAsync(string connectionId, string targetMemberId)
    {
        if (!_connections.TryGetValue(connectionId, out var info))
            return HubActionResult.Fail("Chưa kết nối tới phòng.");
        if (!_rooms.TryGetValue(info.RoomCode, out var session))
            return HubActionResult.Fail("Phòng không tồn tại.");

        await session.Lock.WaitAsync();
        try
        {
            var requester = session.Members.FirstOrDefault(m => m.Id == info.MemberId);
            if (requester is null || !requester.IsHost)
                return HubActionResult.Fail("Chỉ chủ phòng mới có thể xóa thành viên.");
            if (!string.IsNullOrEmpty(session.ActiveGameType))
                return HubActionResult.Fail("Chỉ có thể xóa thành viên khi đang ở sảnh chờ.");

            var target = session.Members.FirstOrDefault(m => m.Id == targetMemberId && !m.IsHost);
            if (target is null)
                return HubActionResult.Fail("Không tìm thấy thành viên này.");

            if (session.MemberConnections.Remove(target.Id, out var conns))
            {
                foreach (var cid in conns)
                {
                    _connections.TryRemove(cid, out _);
                }
            }

            session.Members.Remove(target);
            session.ActiveCredentials.Remove(target.Id);
            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await BroadcastStateLockedAsync(session);
            return HubActionResult.Success();
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task DisconnectMemberAsync(string connectionId)
    {
        if (!_connections.TryRemove(connectionId, out var info)) return;
        if (!_rooms.TryGetValue(info.RoomCode, out var session)) return;

        await session.Lock.WaitAsync();
        try
        {
            if (session.MemberConnections.TryGetValue(info.MemberId, out var set))
            {
                set.Remove(connectionId);
                if (set.Count == 0)
                {
                    var member = session.Members.FirstOrDefault(m => m.Id == info.MemberId);
                    if (member is not null) member.IsConnected = false;
                }
            }
            await BroadcastStateLockedAsync(session);
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task<HubActionResult> SelectGameAsync(string connectionId, string gameType)
    {
        if (!_connections.TryGetValue(connectionId, out var info))
            return HubActionResult.Fail("Chưa kết nối tới phòng.");
        if (!_rooms.TryGetValue(info.RoomCode, out var session))
            return HubActionResult.Fail("Phòng không tồn tại.");
        if (!GameLimits.ContainsKey(gameType))
            return HubActionResult.Fail("Trò chơi không hợp lệ.");

        await session.Lock.WaitAsync();
        try
        {
            var member = session.Members.FirstOrDefault(m => m.Id == info.MemberId);
            if (member is null || !member.IsHost)
                return HubActionResult.Fail("Chỉ chủ phòng mới có thể chọn trò chơi.");

            session.SelectedGame = gameType.ToLowerInvariant();
            session.EnabledExpansions.Clear();
            if (session.SelectedGame == "werewolf" && session.WerewolfRoles.Count == 0)
            {
                session.WerewolfRoles = WerewolfEngine.BuildRecommendedRoles(Math.Max(5, session.Members.Count));
            }
            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await BroadcastStateLockedAsync(session);
            return HubActionResult.Success();
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task<HubActionResult> SetWerewolfRolesAsync(string connectionId, IReadOnlyList<string> roleNames)
    {
        if (!_connections.TryGetValue(connectionId, out var info))
            return HubActionResult.Fail("Chưa kết nối tới phòng.");
        if (!_rooms.TryGetValue(info.RoomCode, out var session))
            return HubActionResult.Fail("Phòng không tồn tại.");

        var parsed = new List<WerewolfRole>();
        foreach (var name in roleNames ?? [])
        {
            if (Enum.TryParse<WerewolfRole>(name, true, out var role))
                parsed.Add(role);
        }

        await session.Lock.WaitAsync();
        try
        {
            var member = session.Members.FirstOrDefault(m => m.Id == info.MemberId);
            if (member is null || !member.IsHost)
                return HubActionResult.Fail("Chỉ chủ phòng mới có thể thiết lập vai trò.");

            session.WerewolfRoles = parsed;
            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await BroadcastStateLockedAsync(session);
            return HubActionResult.Success();
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task<HubActionResult> ToggleExpansionAsync(string connectionId, string expansionId)
    {
        if (!_connections.TryGetValue(connectionId, out var info))
            return HubActionResult.Fail("Chưa kết nối tới phòng.");
        if (!_rooms.TryGetValue(info.RoomCode, out var session))
            return HubActionResult.Fail("Phòng không tồn tại.");

        await session.Lock.WaitAsync();
        try
        {
            var member = session.Members.FirstOrDefault(m => m.Id == info.MemberId);
            if (member is null || !member.IsHost)
                return HubActionResult.Fail("Chỉ chủ phòng mới có thể thay đổi cài đặt.");

            var key = (expansionId ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(key))
            {
                if (!session.EnabledExpansions.Remove(key))
                    session.EnabledExpansions.Add(key);
            }

            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await BroadcastStateLockedAsync(session);
            return HubActionResult.Success();
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task<HubActionResult> AddBotAsync(string connectionId)
    {
        if (!_connections.TryGetValue(connectionId, out var info))
            return HubActionResult.Fail("Chưa kết nối tới phòng.");
        if (!_rooms.TryGetValue(info.RoomCode, out var session))
            return HubActionResult.Fail("Phòng không tồn tại.");

        await session.Lock.WaitAsync();
        try
        {
            var member = session.Members.FirstOrDefault(m => m.Id == info.MemberId);
            if (member is null || !member.IsHost)
                return HubActionResult.Fail("Chỉ chủ phòng mới có thể thêm máy.");

            var (_, maxPlayers, gameName) = GameLimits[session.SelectedGame];
            if (session.Members.Count >= maxPlayers)
                return HubActionResult.Fail($"{gameName} tối đa {maxPlayers} người chơi.");

            var botNum = 1;
            while (session.Members.Any(m => m.DisplayName.Equals($"Bot {botNum}", StringComparison.OrdinalIgnoreCase)))
                botNum++;

            session.Members.Add(new PartyMember
            {
                Id = $"bot-{Guid.NewGuid():N}"[..10],
                DisplayName = $"Bot {botNum}",
                IsHost = false,
                IsBot = true,
                IsConnected = true
            });

            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await BroadcastStateLockedAsync(session);
            return HubActionResult.Success();
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task<HubActionResult> RemoveBotAsync(string connectionId, string botId)
    {
        if (!_connections.TryGetValue(connectionId, out var info))
            return HubActionResult.Fail("Chưa kết nối tới phòng.");
        if (!_rooms.TryGetValue(info.RoomCode, out var session))
            return HubActionResult.Fail("Phòng không tồn tại.");

        await session.Lock.WaitAsync();
        try
        {
            var member = session.Members.FirstOrDefault(m => m.Id == info.MemberId);
            if (member is null || !member.IsHost)
                return HubActionResult.Fail("Chỉ chủ phòng mới có thể xoá máy.");

            var bot = session.Members.FirstOrDefault(m => m.Id == botId && m.IsBot);
            if (bot is null) return HubActionResult.Fail("Không tìm thấy máy này.");

            session.Members.Remove(bot);
            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await BroadcastStateLockedAsync(session);
            return HubActionResult.Success();
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task<HubActionResult> StartSelectedGameAsync(string connectionId, CancellationToken ct = default)
    {
        if (!_connections.TryGetValue(connectionId, out var info))
            return HubActionResult.Fail("Chưa kết nối tới phòng.");
        if (!_rooms.TryGetValue(info.RoomCode, out var session))
            return HubActionResult.Fail("Phòng không tồn tại.");

        await session.Lock.WaitAsync(ct);
        try
        {
            var member = session.Members.FirstOrDefault(m => m.Id == info.MemberId);
            if (member is null || !member.IsHost)
                return HubActionResult.Fail("Chỉ chủ phòng mới có thể bắt đầu ván đấu.");

            var (minPlayers, maxPlayers, gameName) = GameLimits[session.SelectedGame];
            if (session.Members.Count < minPlayers || session.Members.Count > maxPlayers)
            {
                return HubActionResult.Fail(
                    $"{gameName} cần từ {minPlayers} đến {maxPlayers} người (hiện có {session.Members.Count}).");
            }

            var seeds = session.Members
                .Select(m => new PartyMemberSeed(m.Id, m.DisplayName, m.IsHost, m.IsBot))
                .ToList();

            var launch = session.SelectedGame switch
            {
                "exploding-kittens" => await _ekManager.CreateFromPartyAsync(seeds, session.EnabledExpansions, ct),
                "bang" => await _bangManager.CreateFromPartyAsync(seeds, session.EnabledExpansions, ct),
                "uno" => await _unoManager.CreateFromPartyAsync(seeds, session.EnabledExpansions, ct),
                "ninja" => await _ninjaManager.CreateFromPartyAsync(seeds, ct),
                "nana" => await _nanaManager.CreateFromPartyAsync(seeds, ct),
                "avalon" => await _avalonManager.CreateFromPartyAsync(seeds, session.EnabledExpansions, ct),
                "splendor" => await _splendorManager.CreateFromPartyAsync(seeds, session.EnabledExpansions, ct),
                "skull" => await _skullManager.CreateFromPartyAsync(seeds, ct),
                "side-effects" => await _sideEffectsManager.CreateFromPartyAsync(seeds, session.EnabledExpansions, ct),
                "raptor" => await _raptorManager.CreateFromPartyAsync(seeds, ct),
                "seven-ronin" => await _sevenRoninManager.CreateFromPartyAsync(seeds, ct),
                "mr-jack" => await _mrJackManager.CreateFromPartyAsync(seeds, ct),
                "catan" => await _catanManager.CreateFromPartyAsync(seeds, ct),
                "werewolf" => await _werewolfManager.CreateFromPartyAsync(
                    seeds,
                    session.WerewolfRoles.Count > 0 ? session.WerewolfRoles : null,
                    ct),
                _ => PartyGameLaunchResult.Fail("Trò chơi không được hỗ trợ.")
            };

            if (!launch.Ok)
                return HubActionResult.Fail(launch.Error ?? "Không thể khởi tạo ván đấu.");

            session.ActiveGameType = session.SelectedGame;
            session.ActiveCredentials = launch.MemberCredentials;
            session.LastActivityUtc = DateTimeOffset.UtcNow;

            await BroadcastStateLockedAsync(session);
            return HubActionResult.Success();
        }
        finally
        {
            session.Lock.Release();
        }
    }

    public async Task<HubActionResult> ReturnToLobbyAsync(string connectionId)
    {
        if (!_connections.TryGetValue(connectionId, out var info))
            return HubActionResult.Fail("Chưa kết nối tới phòng.");
        if (!_rooms.TryGetValue(info.RoomCode, out var session))
            return HubActionResult.Fail("Phòng không tồn tại.");

        await session.Lock.WaitAsync();
        try
        {
            var member = session.Members.FirstOrDefault(m => m.Id == info.MemberId);
            if (member is null || !member.IsHost)
                return HubActionResult.Fail("Chỉ chủ phòng mới có thể đưa cả phòng về sảnh.");

            session.ActiveGameType = null;
            session.ActiveCredentials = [];
            session.LastActivityUtc = DateTimeOffset.UtcNow;
            await BroadcastStateLockedAsync(session);
            return HubActionResult.Success();
        }
        finally
        {
            session.Lock.Release();
        }
    }

    private async Task BroadcastStateLockedAsync(PartyRoomSession session)
    {
        var membersDto = session.Members
            .Select(m => new PartyMemberViewDto(m.Id, m.DisplayName, m.IsHost, m.IsBot, m.IsConnected))
            .ToList();
        var expansions = session.EnabledExpansions.ToList();
        var wwRoles = session.WerewolfRoles.Select(r => r.ToString()).ToList();

        foreach (var (memberId, connIds) in session.MemberConnections)
        {
            if (connIds.Count == 0) continue;
            var member = session.Members.FirstOrDefault(m => m.Id == memberId);
            if (member is null) continue;

            PartyActiveGameDto? activeGame = null;
            if (!string.IsNullOrEmpty(session.ActiveGameType) &&
                session.ActiveCredentials.TryGetValue(memberId, out var creds))
            {
                activeGame = new PartyActiveGameDto(
                    session.ActiveGameType,
                    creds.GameRoomCode,
                    creds.GamePlayerId,
                    creds.GameReconnectToken,
                    creds.DisplayName);
            }

            var view = new PartyRoomViewDto(
                session.RoomCode,
                memberId,
                member.IsHost,
                session.SelectedGame,
                expansions,
                wwRoles,
                membersDto,
                activeGame);

            foreach (var connId in connIds)
            {
                await _hubContext.Clients.Client(connId).SendAsync("PartyStateUpdated", view);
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
                if (session.LastActivityUtc <= cutoff && session.MemberConnections.Values.All(s => s.Count == 0))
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
