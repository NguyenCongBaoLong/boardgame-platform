using System.Text.Json.Serialization;

namespace BoardGame.Engine;

public sealed record CatanActionResult(bool IsOk, string? Error = null)
{
    public static CatanActionResult Ok() => new(true);
    public static CatanActionResult Fail(string error) => new(false, error);
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CatanPhase
{
    WaitingForPlayers,
    SetupSettlement,
    SetupRoad,
    RollDice,
    MoveRobber,
    MainTurn,
    GameOver
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CatanResource
{
    Wood,
    Brick,
    Sheep,
    Wheat,
    Ore,
    Desert
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CatanDevCardKind
{
    Knight,
    VictoryPoint,
    YearOfPlenty,
    Monopoly
}

public sealed class CatanHex
{
    public int Id { get; set; }
    public int Q { get; set; }
    public int R { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public CatanResource Resource { get; set; }
    public int NumberToken { get; set; } // 0 for desert
}

public sealed class CatanVertex
{
    public int Id { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public List<int> AdjacentHexIds { get; set; } = [];
    public List<int> NeighborVertexIds { get; set; } = [];
    public string? OwnerPlayerId { get; set; }
    public bool IsCity { get; set; }
}

public sealed class CatanEdge
{
    public int Id { get; set; }
    public int VertexA { get; set; }
    public int VertexB { get; set; }
    public string? OwnerPlayerId { get; set; }
}

public sealed class CatanPlayer
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public int SeatIndex { get; set; }
    public string Color { get; set; } = "#ef4444";
    public bool IsHost { get; set; }
    public bool IsBot { get; set; }
    public bool IsConnected { get; set; } = true;
    public Dictionary<CatanResource, int> Resources { get; set; } = CreateEmptyResources();
    public List<CatanDevCardKind> DevCards { get; set; } = [];
    public int KnightsPlayed { get; set; }
    public int SecretVpCards { get; set; }

    public int TotalResourceCount => Resources.Values.Sum();

    public static Dictionary<CatanResource, int> CreateEmptyResources() => new()
    {
        [CatanResource.Wood] = 0,
        [CatanResource.Brick] = 0,
        [CatanResource.Sheep] = 0,
        [CatanResource.Wheat] = 0,
        [CatanResource.Ore] = 0
    };
}

public sealed record CatanTradeOffer(
    string Id,
    string FromPlayerId,
    string FromPlayerName,
    string ToPlayerId,
    string ToPlayerName,
    CatanResource GiveResource,
    int GiveAmount,
    CatanResource WantResource,
    int WantAmount);

public sealed class CatanRoomState
{
    public const int TargetVp = 10;

    public string RoomCode { get; set; } = string.Empty;
    public CatanPhase Phase { get; set; } = CatanPhase.WaitingForPlayers;
    public List<CatanPlayer> Players { get; set; } = [];
    public List<CatanHex> Hexes { get; set; } = [];
    public List<CatanVertex> Vertices { get; set; } = [];
    public List<CatanEdge> Edges { get; set; } = [];

    public int RobberHexId { get; set; }
    public List<CatanDevCardKind> DevDeck { get; set; } = [];

    // Snake setup order: [0, 1, 2, 3, 3, 2, 1, 0]
    public List<int> SetupOrder { get; set; } = [];
    public int SetupStepIndex { get; set; }
    public int? LastSetupSettlementVertexId { get; set; }

    public int CurrentPlayerIndex { get; set; }
    public int TurnNumber { get; set; } = 1;
    public int LastDie1 { get; set; }
    public int LastDie2 { get; set; }

    public string? LongestRoadPlayerId { get; set; }
    public int LongestRoadLength { get; set; }
    public string? LargestArmyPlayerId { get; set; }
    public int LargestArmySize { get; set; }

    public bool DevCardPlayedThisTurn { get; set; }
    public List<CatanDevCardKind> DevCardsBoughtThisTurn { get; set; } = [];
    public List<CatanTradeOffer> PendingTrades { get; set; } = [];

    public string? WinnerPlayerId { get; set; }
    public string? WinSummary { get; set; }
    public List<string> ActionLog { get; set; } = [];
}

public sealed record CatanPlayerPublicDto(
    string Id,
    string DisplayName,
    int SeatIndex,
    string Color,
    bool IsHost,
    bool IsBot,
    bool IsConnected,
    bool IsCurrentTurn,
    int TotalResources,
    int DevCardCount,
    int KnightsPlayed,
    int PublicVp,
    bool HasLongestRoad,
    bool HasLargestArmy);

public sealed record CatanPlayerViewDto(
    string RoomCode,
    CatanPhase Phase,
    string ViewerPlayerId,
    string? CurrentPlayerId,
    bool IsMyTurn,
    int TurnNumber,
    int LastDie1,
    int LastDie2,
    int RobberHexId,
    Dictionary<CatanResource, int> MyResources,
    IReadOnlyList<CatanDevCardKind> MyDevCards,
    int MyTotalVp,
    IReadOnlyList<CatanHex> Hexes,
    IReadOnlyList<CatanVertex> Vertices,
    IReadOnlyList<CatanEdge> Edges,
    IReadOnlyList<CatanPlayerPublicDto> Players,
    string? LongestRoadPlayerId,
    string? LargestArmyPlayerId,
    IReadOnlyList<CatanTradeOffer> PendingTrades,
    bool DevCardPlayedThisTurn,
    string? WinnerPlayerId,
    string? WinSummary,
    IReadOnlyList<string> ActionLog);

public static class CatanEngine
{
    public const int MinPlayers = 3;
    public const int MaxPlayers = 4;
    private static readonly string[] SeatColors = ["#ef4444", "#3b82f6", "#f59e0b", "#22c55e"];
    public static readonly CatanResource[] TradeResources =
        [CatanResource.Wood, CatanResource.Brick, CatanResource.Sheep, CatanResource.Wheat, CatanResource.Ore];

    public static CatanRoomState CreateRoom(string roomCode, string hostId, string hostName)
    {
        var state = new CatanRoomState
        {
            RoomCode = roomCode.Trim().ToUpperInvariant(),
            Phase = CatanPhase.WaitingForPlayers
        };
        state.Players.Add(new CatanPlayer
        {
            Id = hostId,
            DisplayName = hostName.Trim(),
            SeatIndex = 0,
            Color = SeatColors[0],
            IsHost = true,
            IsConnected = true
        });
        AppendLog(state, $"🏝️ {hostName.Trim()} đã tạo phòng Catan ({state.RoomCode}).");
        return state;
    }

    public static CatanActionResult AddPlayer(CatanRoomState state, string playerId, string displayName)
    {
        if (state.Phase != CatanPhase.WaitingForPlayers) return CatanActionResult.Fail("Ván đấu đã bắt đầu.");
        if (state.Players.Count >= MaxPlayers) return CatanActionResult.Fail($"Catan tối đa {MaxPlayers} người chơi.");
        if (state.Players.Any(p => p.Id == playerId)) return CatanActionResult.Ok();

        var seat = state.Players.Count;
        state.Players.Add(new CatanPlayer
        {
            Id = playerId,
            DisplayName = displayName.Trim(),
            SeatIndex = seat,
            Color = SeatColors[seat % SeatColors.Length],
            IsConnected = true
        });
        AppendLog(state, $"🏝️ {displayName.Trim()} đã tham gia đảo Catan.");
        return CatanActionResult.Ok();
    }

    public static CatanActionResult AddBot(CatanRoomState state, string requesterId)
    {
        var host = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (host is null || !host.IsHost) return CatanActionResult.Fail("Chỉ chủ phòng mới có thể thêm máy.");
        if (state.Players.Count >= MaxPlayers) return CatanActionResult.Fail($"Phòng đã đủ {MaxPlayers} người.");

        var seat = state.Players.Count;
        state.Players.Add(new CatanPlayer
        {
            Id = $"bot-{Guid.NewGuid():N}"[..12],
            DisplayName = $"Bot Lãnh Chúa {seat}",
            SeatIndex = seat,
            Color = SeatColors[seat % SeatColors.Length],
            IsBot = true,
            IsConnected = true
        });
        AppendLog(state, $"🤖 Bot Lãnh Chúa {seat} đã tham gia đảo Catan.");
        return CatanActionResult.Ok();
    }

    public static CatanActionResult StartGame(CatanRoomState state, string requesterId, Random? rng = null)
    {
        var host = state.Players.FirstOrDefault(p => p.Id == requesterId);
        if (host is null || !host.IsHost) return CatanActionResult.Fail("Chỉ chủ phòng mới có thể bắt đầu.");
        if (state.Players.Count < MinPlayers || state.Players.Count > MaxPlayers)
            return CatanActionResult.Fail($"Catan cần từ {MinPlayers} đến {MaxPlayers} người chơi.");

        rng ??= Random.Shared;
        for (var i = 0; i < state.Players.Count; i++)
        {
            var p = state.Players[i];
            p.SeatIndex = i;
            p.Color = SeatColors[i % SeatColors.Length];
            p.Resources = CatanPlayer.CreateEmptyResources();
            p.DevCards = [];
            p.KnightsPlayed = 0;
            p.SecretVpCards = 0;
        }

        BuildIslandGraph(state, rng);
        state.DevDeck = BuildDevDeck(rng);
        state.SetupOrder = [.. Enumerable.Range(0, state.Players.Count), .. Enumerable.Range(0, state.Players.Count).Reverse()];
        state.SetupStepIndex = 0;
        state.LastSetupSettlementVertexId = null;
        state.CurrentPlayerIndex = state.SetupOrder[0];
        state.TurnNumber = 1;
        state.LastDie1 = 0;
        state.LastDie2 = 0;
        state.LongestRoadPlayerId = null;
        state.LongestRoadLength = 0;
        state.LargestArmyPlayerId = null;
        state.LargestArmySize = 0;
        state.DevCardPlayedThisTurn = false;
        state.DevCardsBoughtThisTurn = [];
        state.PendingTrades = [];
        state.WinnerPlayerId = null;
        state.WinSummary = null;
        state.Phase = CatanPhase.SetupSettlement;

        AppendLog(state, $"🏝️ Đảo Catan khởi tranh với {state.Players.Count} người! Giai đoạn đặt Làng + Đường khởi đầu — Lượt của {state.Players[state.CurrentPlayerIndex].DisplayName}.");
        return CatanActionResult.Ok();
    }

    public static CatanActionResult RestartGame(CatanRoomState state, string requesterId, Random? rng = null)
    {
        state.Phase = CatanPhase.WaitingForPlayers;
        return StartGame(state, requesterId, rng);
    }

    public static CatanActionResult PlaceSettlement(CatanRoomState state, string playerId, int vertexId)
    {
        if (state.Phase is not (CatanPhase.SetupSettlement or CatanPhase.MainTurn))
            return CatanActionResult.Fail("Hiện không thể xây Làng.");

        var player = state.Players[state.CurrentPlayerIndex];
        if (player.Id != playerId) return CatanActionResult.Fail("Chưa tới lượt bạn.");

        var v = state.Vertices.FirstOrDefault(x => x.Id == vertexId);
        if (v is null) return CatanActionResult.Fail("Đỉnh không hợp lệ.");
        if (v.OwnerPlayerId is not null) return CatanActionResult.Fail("Vị trí này đã có Làng/Thành phố.");
        if (v.NeighborVertexIds.Any(nid => state.Vertices[nid].OwnerPlayerId is not null))
            return CatanActionResult.Fail("Luật khoảng cách Catan: không được xây Làng sát cạnh Làng khác!");

        if (state.Phase == CatanPhase.MainTurn)
        {
            var hasOwnRoad = state.Edges.Any(e => e.OwnerPlayerId == player.Id && (e.VertexA == v.Id || e.VertexB == v.Id));
            if (!hasOwnRoad) return CatanActionResult.Fail("Làng mới phải nối với 1 Con Đường của bạn!");
            if (!HasResources(player, (CatanResource.Wood, 1), (CatanResource.Brick, 1), (CatanResource.Sheep, 1), (CatanResource.Wheat, 1)))
                return CatanActionResult.Fail("Cần 1 Gỗ, 1 Gạch, 1 Cừu, 1 Lúa để xây Làng.");
            SpendResources(player, (CatanResource.Wood, 1), (CatanResource.Brick, 1), (CatanResource.Sheep, 1), (CatanResource.Wheat, 1));
        }

        v.OwnerPlayerId = player.Id;
        v.IsCity = false;

        if (state.Phase == CatanPhase.SetupSettlement)
        {
            state.LastSetupSettlementVertexId = v.Id;
            // Second round of setup grants starting resources!
            if (state.SetupStepIndex >= state.Players.Count)
            {
                foreach (var hid in v.AdjacentHexIds)
                {
                    var res = state.Hexes[hid].Resource;
                    if (res != CatanResource.Desert) player.Resources[res]++;
                }
            }
            state.Phase = CatanPhase.SetupRoad;
            AppendLog(state, $"🏠 {player.DisplayName} đặt Làng khởi đầu — hãy chọn 1 Con Đường nối liền!");
            return CatanActionResult.Ok();
        }

        AppendLog(state, $"🏠 {player.DisplayName} xây thêm 1 Làng mới!");
        RecalculateAwards(state);
        CheckVictory(state, player);
        return CatanActionResult.Ok();
    }

    public static CatanActionResult PlaceRoad(CatanRoomState state, string playerId, int edgeId)
    {
        if (state.Phase is not (CatanPhase.SetupRoad or CatanPhase.MainTurn))
            return CatanActionResult.Fail("Hiện không thể xây Đường.");

        var player = state.Players[state.CurrentPlayerIndex];
        if (player.Id != playerId) return CatanActionResult.Fail("Chưa tới lượt bạn.");

        var edge = state.Edges.FirstOrDefault(e => e.Id == edgeId);
        if (edge is null || edge.OwnerPlayerId is not null) return CatanActionResult.Fail("Đoạn đường không hợp lệ hoặc đã có chủ.");

        if (state.Phase == CatanPhase.SetupRoad)
        {
            if (edge.VertexA != state.LastSetupSettlementVertexId && edge.VertexB != state.LastSetupSettlementVertexId)
                return CatanActionResult.Fail("Đường khởi đầu phải nối trực tiếp với Làng bạn vừa đặt!");

            edge.OwnerPlayerId = player.Id;
            state.SetupStepIndex++;
            if (state.SetupStepIndex >= state.SetupOrder.Count)
            {
                state.CurrentPlayerIndex = 0;
                state.Phase = CatanPhase.RollDice;
                AppendLog(state, $"🎲 Hoàn tất khởi đầu! Vòng 1 bắt đầu — {state.Players[0].DisplayName} hãy đổ 2 xúc xắc!");
            }
            else
            {
                state.CurrentPlayerIndex = state.SetupOrder[state.SetupStepIndex];
                state.Phase = CatanPhase.SetupSettlement;
            }
            return CatanActionResult.Ok();
        }

        // MainTurn road validation
        var connected = IsVertexConnectedForPlayer(state, player.Id, edge.VertexA) ||
                        IsVertexConnectedForPlayer(state, player.Id, edge.VertexB);
        if (!connected) return CatanActionResult.Fail("Đường phải nối với Làng hoặc Đường hiện có của bạn!");
        if (!HasResources(player, (CatanResource.Wood, 1), (CatanResource.Brick, 1)))
            return CatanActionResult.Fail("Cần 1 Gỗ và 1 Gạch để xây Đường.");

        SpendResources(player, (CatanResource.Wood, 1), (CatanResource.Brick, 1));
        edge.OwnerPlayerId = player.Id;
        AppendLog(state, $"🛣️ {player.DisplayName} xây thêm 1 Con Đường!");
        RecalculateAwards(state);
        CheckVictory(state, player);
        return CatanActionResult.Ok();
    }

    public static CatanActionResult UpgradeCity(CatanRoomState state, string playerId, int vertexId)
    {
        if (state.Phase != CatanPhase.MainTurn) return CatanActionResult.Fail("Chỉ được nâng Thành phố trong lượt chính.");
        var player = state.Players[state.CurrentPlayerIndex];
        if (player.Id != playerId) return CatanActionResult.Fail("Chưa tới lượt bạn.");

        var v = state.Vertices.FirstOrDefault(x => x.Id == vertexId);
        if (v is null || v.OwnerPlayerId != player.Id || v.IsCity)
            return CatanActionResult.Fail("Chọn 1 Làng của chính bạn để nâng cấp lên Thành phố.");
        if (!HasResources(player, (CatanResource.Wheat, 2), (CatanResource.Ore, 3)))
            return CatanActionResult.Fail("Cần 2 Lúa và 3 Đá để nâng cấp Thành phố.");

        SpendResources(player, (CatanResource.Wheat, 2), (CatanResource.Ore, 3));
        v.IsCity = true;
        AppendLog(state, $"🏰 {player.DisplayName} nâng cấp Làng lên THÀNH PHỐ (+2 điểm, sản xuất ×2)!");
        CheckVictory(state, player);
        return CatanActionResult.Ok();
    }

    public static CatanActionResult RollDice(CatanRoomState state, string playerId, Random? rng = null)
    {
        if (state.Phase != CatanPhase.RollDice) return CatanActionResult.Fail("Hiện không phải bước đổ xúc xắc.");
        var player = state.Players[state.CurrentPlayerIndex];
        if (player.Id != playerId) return CatanActionResult.Fail("Chưa tới lượt bạn.");

        rng ??= Random.Shared;
        state.LastDie1 = rng.Next(1, 7);
        state.LastDie2 = rng.Next(1, 7);
        var sum = state.LastDie1 + state.LastDie2;

        if (sum == 7)
        {
            // Players with >7 resources discard half
            foreach (var p in state.Players.Where(p => p.TotalResourceCount > 7))
            {
                var toDrop = p.TotalResourceCount / 2;
                for (var i = 0; i < toDrop; i++)
                {
                    var maxRes = TradeResources.Where(r => p.Resources[r] > 0).OrderByDescending(r => p.Resources[r]).First();
                    p.Resources[maxRes]--;
                }
                AppendLog(state, $"🏴‍☠️ {p.DisplayName} cầm quá 7 lá tài nguyên — bị cướp mất {toDrop} lá!");
            }
            state.Phase = CatanPhase.MoveRobber;
            AppendLog(state, $"🎲 {player.DisplayName} đổ ra 7 ({state.LastDie1}+{state.LastDie2})! Hãy bấm chọn 1 ô đất để di chuyển Kẻ Cướp 🏴‍☠️!");
            return CatanActionResult.Ok();
        }

        // Produce resources
        var producedSummary = new List<string>();
        foreach (var hex in state.Hexes.Where(h => h.NumberToken == sum && h.Id != state.RobberHexId && h.Resource != CatanResource.Desert))
        {
            foreach (var v in state.Vertices.Where(v => v.OwnerPlayerId is not null && v.AdjacentHexIds.Contains(hex.Id)))
            {
                var owner = state.Players.First(p => p.Id == v.OwnerPlayerId);
                var amt = v.IsCity ? 2 : 1;
                owner.Resources[hex.Resource] += amt;
                producedSummary.Add($"{owner.DisplayName} +{amt} {ResName(hex.Resource)}");
            }
        }

        state.Phase = CatanPhase.MainTurn;
        AppendLog(
            state,
            producedSummary.Count > 0
                ? $"🎲 {player.DisplayName} đổ ra {sum} ({state.LastDie1}+{state.LastDie2}): {string.Join(", ", producedSummary.Take(6))}."
                : $"🎲 {player.DisplayName} đổ ra {sum} ({state.LastDie1}+{state.LastDie2}) — không ai thu được tài nguyên.");
        return CatanActionResult.Ok();
    }

    public static CatanActionResult MoveRobber(CatanRoomState state, string playerId, int hexId, Random? rng = null)
    {
        if (state.Phase != CatanPhase.MoveRobber) return CatanActionResult.Fail("Hiện không phải bước đặt Kẻ Cướp.");
        var player = state.Players[state.CurrentPlayerIndex];
        if (player.Id != playerId) return CatanActionResult.Fail("Chưa tới lượt bạn.");
        if (hexId < 0 || hexId >= state.Hexes.Count || hexId == state.RobberHexId)
            return CatanActionResult.Fail("Hãy chọn 1 ô đất khác vị trí Kẻ Cướp hiện tại.");

        rng ??= Random.Shared;
        state.RobberHexId = hexId;

        // Steal 1 random resource from an opponent adjacent to this hex
        var victimIds = state.Vertices
            .Where(v => v.OwnerPlayerId is not null && v.OwnerPlayerId != player.Id && v.AdjacentHexIds.Contains(hexId))
            .Select(v => v.OwnerPlayerId!)
            .Distinct()
            .ToList();

        var stolenMsg = "";
        var victim = victimIds
            .Select(id => state.Players.First(p => p.Id == id))
            .Where(p => p.TotalResourceCount > 0)
            .OrderByDescending(p => p.TotalResourceCount)
            .FirstOrDefault();

        if (victim is not null)
        {
            var pool = TradeResources.SelectMany(r => Enumerable.Repeat(r, victim.Resources[r])).ToList();
            var stolen = pool[rng.Next(pool.Count)];
            victim.Resources[stolen]--;
            player.Resources[stolen]++;
            stolenMsg = $" và cướp được 1 {ResName(stolen)} từ {victim.DisplayName}!";
        }

        state.Phase = CatanPhase.MainTurn;
        AppendLog(state, $"🏴‍☠️ {player.DisplayName} đặt Kẻ Cướp lên ô #{hexId + 1}{stolenMsg}");
        return CatanActionResult.Ok();
    }

    public static CatanActionResult BankTrade(CatanRoomState state, string playerId, CatanResource give, CatanResource receive)
    {
        if (state.Phase != CatanPhase.MainTurn) return CatanActionResult.Fail("Chỉ được đổi ngân hàng trong lượt chính.");
        var player = state.Players[state.CurrentPlayerIndex];
        if (player.Id != playerId) return CatanActionResult.Fail("Chưa tới lượt bạn.");
        if (give == CatanResource.Desert || receive == CatanResource.Desert || give == receive)
            return CatanActionResult.Fail("Loại tài nguyên đổi không hợp lệ.");
        if (player.Resources[give] < 4)
            return CatanActionResult.Fail($"Cần ít nhất 4 {ResName(give)} để đổi 4:1 với Ngân hàng.");

        player.Resources[give] -= 4;
        player.Resources[receive] += 1;
        AppendLog(state, $"🏦 {player.DisplayName} đổi 4 {ResName(give)} lấy 1 {ResName(receive)} từ Ngân hàng.");
        return CatanActionResult.Ok();
    }

    public static CatanActionResult BuyDevCard(CatanRoomState state, string playerId)
    {
        if (state.Phase != CatanPhase.MainTurn) return CatanActionResult.Fail("Chỉ được mua Thẻ Phát Triển trong lượt chính.");
        var player = state.Players[state.CurrentPlayerIndex];
        if (player.Id != playerId) return CatanActionResult.Fail("Chưa tới lượt bạn.");
        if (state.DevDeck.Count == 0) return CatanActionResult.Fail("Đã hết Thẻ Phát Triển.");
        if (!HasResources(player, (CatanResource.Sheep, 1), (CatanResource.Wheat, 1), (CatanResource.Ore, 1)))
            return CatanActionResult.Fail("Cần 1 Cừu, 1 Lúa, 1 Đá để mua Thẻ Phát Triển.");

        SpendResources(player, (CatanResource.Sheep, 1), (CatanResource.Wheat, 1), (CatanResource.Ore, 1));
        var card = state.DevDeck[^1];
        state.DevDeck.RemoveAt(state.DevDeck.Count - 1);

        if (card == CatanDevCardKind.VictoryPoint)
        {
            player.SecretVpCards++;
            AppendLog(state, $"📜 {player.DisplayName} mua 1 Thẻ Phát Triển (+1 điểm bí mật!).");
            CheckVictory(state, player);
        }
        else
        {
            player.DevCards.Add(card);
            state.DevCardsBoughtThisTurn.Add(card);
            AppendLog(state, $"📜 {player.DisplayName} mua 1 Thẻ Phát Triển.");
        }
        return CatanActionResult.Ok();
    }

    public static CatanActionResult PlayDevCard(CatanRoomState state, string playerId, CatanDevCardKind kind, CatanResource? chosenRes = null)
    {
        if (state.Phase != CatanPhase.MainTurn) return CatanActionResult.Fail("Chỉ được dùng Thẻ Phát Triển trong lượt chính.");
        var player = state.Players[state.CurrentPlayerIndex];
        if (player.Id != playerId) return CatanActionResult.Fail("Chưa tới lượt bạn.");
        if (state.DevCardPlayedThisTurn)
            return CatanActionResult.Fail("Mỗi lượt chỉ được sử dụng tối đa 1 Thẻ Phát Triển.");
        var ownedCount = player.DevCards.Count(c => c == kind);
        if (ownedCount == 0) return CatanActionResult.Fail("Bạn không có thẻ này.");
        var boughtThisTurn = state.DevCardsBoughtThisTurn.Count(c => c == kind);
        if (ownedCount <= boughtThisTurn)
            return CatanActionResult.Fail("Không thể dùng Thẻ Phát Triển vừa mua trong cùng lượt — hãy chờ lượt sau!");

        player.DevCards.Remove(kind);
        state.DevCardPlayedThisTurn = true;

        switch (kind)
        {
            case CatanDevCardKind.Knight:
                player.KnightsPlayed++;
                RecalculateAwards(state);
                state.Phase = CatanPhase.MoveRobber;
                AppendLog(state, $"⚔️ {player.DisplayName} dùng Hiệp Sĩ (tổng {player.KnightsPlayed}) — hãy chọn ô đặt Kẻ Cướp!");
                CheckVictory(state, player);
                break;

            case CatanDevCardKind.YearOfPlenty:
                var res = chosenRes is { } r && r != CatanResource.Desert ? r : CatanResource.Ore;
                player.Resources[res] += 2;
                AppendLog(state, $"🌾 {player.DisplayName} dùng Mùa Bội Thu — nhận ngay +2 {ResName(res)}!");
                break;

            case CatanDevCardKind.Monopoly:
                var targetRes = chosenRes is { } mr && mr != CatanResource.Desert ? mr : CatanResource.Wheat;
                var totalStolen = 0;
                foreach (var other in state.Players.Where(p => p.Id != player.Id))
                {
                    totalStolen += other.Resources[targetRes];
                    other.Resources[targetRes] = 0;
                }
                player.Resources[targetRes] += totalStolen;
                AppendLog(state, $"💰 {player.DisplayName} dùng Độc Quyền {ResName(targetRes)} — gom tổng cộng {totalStolen} lá từ cả bàn!");
                break;
        }
        return CatanActionResult.Ok();
    }

    public static CatanActionResult OfferTrade(
        CatanRoomState state,
        string fromPlayerId,
        string toPlayerId,
        CatanResource giveRes,
        int giveAmt,
        CatanResource wantRes,
        int wantAmt)
    {
        if (state.Phase != CatanPhase.MainTurn) return CatanActionResult.Fail("Chỉ được giao dịch trong lượt chính.");
        var from = state.Players[state.CurrentPlayerIndex];
        if (from.Id != fromPlayerId) return CatanActionResult.Fail("Chỉ người đang trong lượt mới có thể gửi đề nghị giao dịch.");
        var to = state.Players.FirstOrDefault(p => p.Id == toPlayerId);
        if (to is null || to.Id == from.Id) return CatanActionResult.Fail("Người nhận giao dịch không hợp lệ.");
        if (giveRes == CatanResource.Desert || wantRes == CatanResource.Desert || giveRes == wantRes)
            return CatanActionResult.Fail("Loại tài nguyên giao dịch không hợp lệ.");
        if (giveAmt < 1 || giveAmt > 6 || wantAmt < 1 || wantAmt > 6)
            return CatanActionResult.Fail("Số lượng giao dịch phải từ 1 đến 6.");
        if (from.Resources[giveRes] < giveAmt)
            return CatanActionResult.Fail($"Bạn không đủ {giveAmt} {ResName(giveRes)}.");

        if (to.IsBot)
        {
            if (to.Resources[wantRes] >= wantAmt && giveAmt >= wantAmt)
            {
                from.Resources[giveRes] -= giveAmt;
                from.Resources[wantRes] += wantAmt;
                to.Resources[wantRes] -= wantAmt;
                to.Resources[giveRes] += giveAmt;
                AppendLog(state, $"🤝 {to.DisplayName} đồng ý đổi {wantAmt} {ResName(wantRes)} lấy {giveAmt} {ResName(giveRes)} của {from.DisplayName}!");
                return CatanActionResult.Ok();
            }
            return CatanActionResult.Fail($"{to.DisplayName} từ chối giao dịch (không đủ {wantAmt} {ResName(wantRes)} hoặc chưa có lợi).");
        }

        state.PendingTrades.RemoveAll(t => t.FromPlayerId == from.Id && t.ToPlayerId == to.Id);
        var offer = new CatanTradeOffer(
            Guid.NewGuid().ToString("N")[..8],
            from.Id,
            from.DisplayName,
            to.Id,
            to.DisplayName,
            giveRes,
            giveAmt,
            wantRes,
            wantAmt);
        state.PendingTrades.Add(offer);
        AppendLog(state, $"🤝 {from.DisplayName} đề nghị đổi {giveAmt} {ResName(giveRes)} lấy {wantAmt} {ResName(wantRes)} với {to.DisplayName}.");
        return CatanActionResult.Ok();
    }

    public static CatanActionResult AcceptTrade(CatanRoomState state, string playerId, string tradeId)
    {
        if (state.Phase != CatanPhase.MainTurn) return CatanActionResult.Fail("Giao dịch chỉ khả dụng trong lượt chính.");
        var offer = state.PendingTrades.FirstOrDefault(t => t.Id == tradeId);
        if (offer is null) return CatanActionResult.Fail("Đề nghị giao dịch không còn tồn tại.");
        if (offer.ToPlayerId != playerId) return CatanActionResult.Fail("Chỉ người được mời mới có thể chấp nhận.");

        var from = state.Players.FirstOrDefault(p => p.Id == offer.FromPlayerId);
        var to = state.Players.FirstOrDefault(p => p.Id == offer.ToPlayerId);
        if (from is null || to is null) return CatanActionResult.Fail("Không tìm thấy người chơi.");
        if (from.Resources[offer.GiveResource] < offer.GiveAmount)
        {
            state.PendingTrades.Remove(offer);
            return CatanActionResult.Fail($"{from.DisplayName} không còn đủ {offer.GiveAmount} {ResName(offer.GiveResource)}.");
        }
        if (to.Resources[offer.WantResource] < offer.WantAmount)
            return CatanActionResult.Fail($"Bạn không đủ {offer.WantAmount} {ResName(offer.WantResource)} để đổi.");

        from.Resources[offer.GiveResource] -= offer.GiveAmount;
        from.Resources[offer.WantResource] += offer.WantAmount;
        to.Resources[offer.WantResource] -= offer.WantAmount;
        to.Resources[offer.GiveResource] += offer.GiveAmount;
        state.PendingTrades.Remove(offer);
        AppendLog(state, $"✅ {to.DisplayName} đồng ý đổi {offer.WantAmount} {ResName(offer.WantResource)} lấy {offer.GiveAmount} {ResName(offer.GiveResource)} từ {from.DisplayName}!");
        return CatanActionResult.Ok();
    }

    public static CatanActionResult RejectTrade(CatanRoomState state, string playerId, string tradeId)
    {
        var offer = state.PendingTrades.FirstOrDefault(t => t.Id == tradeId);
        if (offer is null) return CatanActionResult.Fail("Đề nghị giao dịch không còn tồn tại.");
        if (offer.ToPlayerId != playerId && offer.FromPlayerId != playerId)
            return CatanActionResult.Fail("Bạn không liên quan đến giao dịch này.");

        state.PendingTrades.Remove(offer);
        AppendLog(state, offer.FromPlayerId == playerId
            ? $"❌ {offer.FromPlayerName} đã hủy đề nghị giao dịch với {offer.ToPlayerName}."
            : $"❌ {offer.ToPlayerName} từ chối giao dịch của {offer.FromPlayerName}.");
        return CatanActionResult.Ok();
    }

    public static CatanActionResult EndTurn(CatanRoomState state, string playerId)
    {
        if (state.Phase != CatanPhase.MainTurn) return CatanActionResult.Fail("Chỉ có thể kết thúc lượt ở giai đoạn chính.");
        var player = state.Players[state.CurrentPlayerIndex];
        if (player.Id != playerId) return CatanActionResult.Fail("Chưa tới lượt bạn.");

        state.DevCardPlayedThisTurn = false;
        state.DevCardsBoughtThisTurn.Clear();
        state.PendingTrades.Clear();
        state.CurrentPlayerIndex = (state.CurrentPlayerIndex + 1) % state.Players.Count;
        if (state.CurrentPlayerIndex == 0) state.TurnNumber++;
        state.Phase = CatanPhase.RollDice;
        AppendLog(state, $"➡️ Lượt của {state.Players[state.CurrentPlayerIndex].DisplayName} — hãy đổ xúc xắc!");
        return CatanActionResult.Ok();
    }

    public static bool StepOneBotAction(CatanRoomState state, Random? rng = null)
    {
        if (state.Phase is CatanPhase.WaitingForPlayers or CatanPhase.GameOver) return false;
        var bot = state.Players[state.CurrentPlayerIndex];
        if (!bot.IsBot) return false;
        rng ??= Random.Shared;

        switch (state.Phase)
        {
            case CatanPhase.SetupSettlement:
            {
                var bestV = state.Vertices
                    .Where(v => v.OwnerPlayerId is null && !v.NeighborVertexIds.Any(n => state.Vertices[n].OwnerPlayerId is not null))
                    .OrderByDescending(v => v.AdjacentHexIds.Sum(hid => PipScore(state.Hexes[hid].NumberToken)))
                    .FirstOrDefault();
                return bestV is not null && PlaceSettlement(state, bot.Id, bestV.Id).IsOk;
            }
            case CatanPhase.SetupRoad:
            {
                var edge = state.Edges.FirstOrDefault(e =>
                    e.OwnerPlayerId is null &&
                    (e.VertexA == state.LastSetupSettlementVertexId || e.VertexB == state.LastSetupSettlementVertexId));
                return edge is not null && PlaceRoad(state, bot.Id, edge.Id).IsOk;
            }
            case CatanPhase.RollDice:
                return RollDice(state, bot.Id, rng).IsOk;

            case CatanPhase.MoveRobber:
            {
                var targetHex = state.Hexes
                    .Where(h => h.Id != state.RobberHexId && h.Resource != CatanResource.Desert)
                    .OrderByDescending(h => state.Vertices.Count(v => v.OwnerPlayerId is not null && v.OwnerPlayerId != bot.Id && v.AdjacentHexIds.Contains(h.Id)))
                    .First();
                return MoveRobber(state, bot.Id, targetHex.Id, rng).IsOk;
            }
            case CatanPhase.MainTurn:
            {
                // 1. Upgrade city if possible
                var ownSet = state.Vertices.FirstOrDefault(v => v.OwnerPlayerId == bot.Id && !v.IsCity);
                if (ownSet is not null && HasResources(bot, (CatanResource.Wheat, 2), (CatanResource.Ore, 3)))
                    return UpgradeCity(state, bot.Id, ownSet.Id).IsOk;

                // 2. Build settlement if possible
                if (HasResources(bot, (CatanResource.Wood, 1), (CatanResource.Brick, 1), (CatanResource.Sheep, 1), (CatanResource.Wheat, 1)))
                {
                    var spot = state.Vertices.FirstOrDefault(v =>
                        v.OwnerPlayerId is null &&
                        !v.NeighborVertexIds.Any(n => state.Vertices[n].OwnerPlayerId is not null) &&
                        state.Edges.Any(e => e.OwnerPlayerId == bot.Id && (e.VertexA == v.Id || e.VertexB == v.Id)));
                    if (spot is not null) return PlaceSettlement(state, bot.Id, spot.Id).IsOk;
                }

                // 3. Build road if possible
                if (HasResources(bot, (CatanResource.Wood, 1), (CatanResource.Brick, 1)))
                {
                    var road = state.Edges.FirstOrDefault(e =>
                        e.OwnerPlayerId is null &&
                        (IsVertexConnectedForPlayer(state, bot.Id, e.VertexA) || IsVertexConnectedForPlayer(state, bot.Id, e.VertexB)));
                    if (road is not null) return PlaceRoad(state, bot.Id, road.Id).IsOk;
                }

                // 4. Buy dev card if possible
                if (state.DevDeck.Count > 0 && HasResources(bot, (CatanResource.Sheep, 1), (CatanResource.Wheat, 1), (CatanResource.Ore, 1)))
                    return BuyDevCard(state, bot.Id).IsOk;

                // 5. Bank trade 4:1 if holding >= 4 of something
                var surplus = TradeResources.FirstOrDefault(r => bot.Resources[r] >= 4);
                if (bot.Resources[surplus] >= 4)
                {
                    var needed = TradeResources.OrderBy(r => bot.Resources[r]).First();
                    if (needed != surplus) return BankTrade(state, bot.Id, surplus, needed).IsOk;
                }

                return EndTurn(state, bot.Id).IsOk;
            }
        }
        return false;
    }

    public static CatanPlayerViewDto ToPlayerView(CatanRoomState state, string viewerId)
    {
        var viewer = state.Players.FirstOrDefault(p => p.Id == viewerId);
        var current = state.Phase != CatanPhase.WaitingForPlayers && state.Players.Count > 0
            ? state.Players[state.CurrentPlayerIndex]
            : null;

        var playersDto = state.Players.Select(p => new CatanPlayerPublicDto(
            p.Id,
            p.DisplayName,
            p.SeatIndex,
            p.Color,
            p.IsHost,
            p.IsBot,
            p.IsConnected,
            current?.Id == p.Id,
            p.TotalResourceCount,
            p.DevCards.Count,
            p.KnightsPlayed,
            ComputeVp(state, p, includeSecret: state.Phase == CatanPhase.GameOver),
            state.LongestRoadPlayerId == p.Id,
            state.LargestArmyPlayerId == p.Id)).ToList();

        return new CatanPlayerViewDto(
            state.RoomCode,
            state.Phase,
            viewerId,
            current?.Id,
            current?.Id == viewerId && state.Phase is not (CatanPhase.WaitingForPlayers or CatanPhase.GameOver),
            state.TurnNumber,
            state.LastDie1,
            state.LastDie2,
            state.RobberHexId,
            viewer is not null ? new Dictionary<CatanResource, int>(viewer.Resources) : CatanPlayer.CreateEmptyResources(),
            viewer?.DevCards.ToList() ?? [],
            viewer is not null ? ComputeVp(state, viewer, includeSecret: true) : 0,
            state.Hexes,
            state.Vertices,
            state.Edges,
            playersDto,
            state.LongestRoadPlayerId,
            state.LargestArmyPlayerId,
            state.PendingTrades.ToList(),
            state.DevCardPlayedThisTurn,
            state.WinnerPlayerId,
            state.WinSummary,
            state.ActionLog.TakeLast(40).ToList());
    }

    private static int ComputeVp(CatanRoomState state, CatanPlayer p, bool includeSecret)
    {
        var vp = state.Vertices.Where(v => v.OwnerPlayerId == p.Id).Sum(v => v.IsCity ? 2 : 1);
        if (state.LongestRoadPlayerId == p.Id) vp += 2;
        if (state.LargestArmyPlayerId == p.Id) vp += 2;
        if (includeSecret) vp += p.SecretVpCards;
        return vp;
    }

    private static void CheckVictory(CatanRoomState state, CatanPlayer player)
    {
        var totalVp = ComputeVp(state, player, includeSecret: true);
        if (totalVp >= CatanRoomState.TargetVp)
        {
            state.Phase = CatanPhase.GameOver;
            state.WinnerPlayerId = player.Id;
            state.WinSummary = $"🏆 {player.DisplayName} đạt {totalVp} điểm Chiến Thắng và làm chủ đảo Catan!";
            AppendLog(state, state.WinSummary);
        }
    }

    private static void RecalculateAwards(CatanRoomState state)
    {
        foreach (var p in state.Players)
        {
            if (p.KnightsPlayed >= 3 && p.KnightsPlayed > state.LargestArmySize)
            {
                state.LargestArmySize = p.KnightsPlayed;
                state.LargestArmyPlayerId = p.Id;
            }
        }

        // Recompute Longest Road from scratch so broken roads revoke/transfer properly
        var lengths = state.Players.ToDictionary(p => p.Id, p => ComputeLongestRoad(state, p.Id));
        if (state.LongestRoadPlayerId is not null)
        {
            var holderLen = lengths.GetValueOrDefault(state.LongestRoadPlayerId, 0);
            if (holderLen < 5)
            {
                state.LongestRoadPlayerId = null;
                state.LongestRoadLength = 0;
            }
            else
            {
                state.LongestRoadLength = holderLen;
            }
        }

        var maxLen = lengths.Count > 0 ? lengths.Values.Max() : 0;
        if (maxLen >= 5)
        {
            var leaders = state.Players.Where(p => lengths[p.Id] == maxLen).ToList();
            if (state.LongestRoadPlayerId is null)
            {
                if (leaders.Count == 1)
                {
                    state.LongestRoadPlayerId = leaders[0].Id;
                    state.LongestRoadLength = maxLen;
                }
            }
            else if (maxLen > state.LongestRoadLength)
            {
                if (leaders.Count == 1)
                {
                    state.LongestRoadPlayerId = leaders[0].Id;
                    state.LongestRoadLength = maxLen;
                }
                else
                {
                    state.LongestRoadPlayerId = null;
                    state.LongestRoadLength = 0;
                }
            }
        }
    }

    private static int ComputeLongestRoad(CatanRoomState state, string playerId)
    {
        var ownEdges = state.Edges.Where(e => e.OwnerPlayerId == playerId).ToList();
        if (ownEdges.Count == 0) return 0;
        var best = 0;
        var used = new HashSet<int>();

        void Dfs(int vertexId, int len)
        {
            if (len > best) best = len;
            var owner = state.Vertices[vertexId].OwnerPlayerId;
            if (len > 0 && owner is not null && owner != playerId) return; // broken by opponent settlement!
            foreach (var e in ownEdges)
            {
                if (used.Contains(e.Id)) continue;
                if (e.VertexA == vertexId || e.VertexB == vertexId)
                {
                    used.Add(e.Id);
                    Dfs(e.VertexA == vertexId ? e.VertexB : e.VertexA, len + 1);
                    used.Remove(e.Id);
                }
            }
        }

        foreach (var vId in ownEdges.SelectMany(e => new[] { e.VertexA, e.VertexB }).Distinct())
            Dfs(vId, 0);
        return best;
    }

    private static bool IsVertexConnectedForPlayer(CatanRoomState state, string playerId, int vertexId)
    {
        var v = state.Vertices[vertexId];
        if (v.OwnerPlayerId == playerId) return true;
        if (v.OwnerPlayerId is not null && v.OwnerPlayerId != playerId) return false;
        return state.Edges.Any(e => e.OwnerPlayerId == playerId && (e.VertexA == vertexId || e.VertexB == vertexId));
    }

    private static void BuildIslandGraph(CatanRoomState state, Random rng)
    {
        state.Hexes = [];
        state.Vertices = [];
        state.Edges = [];

        var resources = new List<CatanResource>
        {
            CatanResource.Wood, CatanResource.Wood, CatanResource.Wood, CatanResource.Wood,
            CatanResource.Sheep, CatanResource.Sheep, CatanResource.Sheep, CatanResource.Sheep,
            CatanResource.Wheat, CatanResource.Wheat, CatanResource.Wheat, CatanResource.Wheat,
            CatanResource.Brick, CatanResource.Brick, CatanResource.Brick,
            CatanResource.Ore, CatanResource.Ore, CatanResource.Ore,
            CatanResource.Desert
        };
        Shuffle(resources, rng);

        var numbers = new List<int> { 2, 3, 3, 4, 4, 5, 5, 6, 6, 8, 8, 9, 9, 10, 10, 11, 11, 12 };
        Shuffle(numbers, rng);

        const double size = 56.0;
        const double centerX = 280.0;
        const double centerY = 240.0;

        var coords = new List<(int q, int r)>();
        for (var r = -2; r <= 2; r++)
        {
            var qMin = Math.Max(-2, -r - 2);
            var qMax = Math.Min(2, -r + 2);
            for (var q = qMin; q <= qMax; q++) coords.Add((q, r));
        }

        var vertexMap = new Dictionary<string, CatanVertex>();
        var edgeMap = new Dictionary<string, CatanEdge>();
        var numIdx = 0;

        for (var i = 0; i < coords.Count; i++)
        {
            var (q, r) = coords[i];
            var cx = Math.Round(centerX + size * Math.Sqrt(3) * (q + r / 2.0), 1);
            var cy = Math.Round(centerY + size * 1.5 * r, 1);
            var res = resources[i];
            var token = res == CatanResource.Desert ? 0 : numbers[numIdx++];
            if (res == CatanResource.Desert) state.RobberHexId = i;

            state.Hexes.Add(new CatanHex { Id = i, Q = q, R = r, X = cx, Y = cy, Resource = res, NumberToken = token });

            var cornerIds = new int[6];
            for (var corner = 0; corner < 6; corner++)
            {
                var angle = Math.PI / 180.0 * (60 * corner - 30);
                var vx = Math.Round(cx + size * Math.Cos(angle), 1);
                var vy = Math.Round(cy + size * Math.Sin(angle), 1);
                var v = state.Vertices.FirstOrDefault(existing =>
                    Math.Abs(existing.X - vx) < 3.0 && Math.Abs(existing.Y - vy) < 3.0);
                if (v is null)
                {
                    v = new CatanVertex { Id = state.Vertices.Count, X = vx, Y = vy };
                    state.Vertices.Add(v);
                }
                if (!v.AdjacentHexIds.Contains(i)) v.AdjacentHexIds.Add(i);
                cornerIds[corner] = v.Id;
            }

            for (var corner = 0; corner < 6; corner++)
            {
                var a = cornerIds[corner];
                var b = cornerIds[(corner + 1) % 6];
                var min = Math.Min(a, b);
                var max = Math.Max(a, b);
                var eKey = $"{min}-{max}";
                if (!edgeMap.ContainsKey(eKey))
                {
                    var edge = new CatanEdge { Id = state.Edges.Count, VertexA = min, VertexB = max };
                    edgeMap[eKey] = edge;
                    state.Edges.Add(edge);
                    if (!state.Vertices[min].NeighborVertexIds.Contains(max)) state.Vertices[min].NeighborVertexIds.Add(max);
                    if (!state.Vertices[max].NeighborVertexIds.Contains(min)) state.Vertices[max].NeighborVertexIds.Add(min);
                }
            }
        }
    }

    private static List<CatanDevCardKind> BuildDevDeck(Random rng)
    {
        var deck = new List<CatanDevCardKind>();
        for (var i = 0; i < 14; i++) deck.Add(CatanDevCardKind.Knight);
        for (var i = 0; i < 5; i++) deck.Add(CatanDevCardKind.VictoryPoint);
        for (var i = 0; i < 3; i++) deck.Add(CatanDevCardKind.YearOfPlenty);
        for (var i = 0; i < 3; i++) deck.Add(CatanDevCardKind.Monopoly);
        Shuffle(deck, rng);
        return deck;
    }

    private static bool HasResources(CatanPlayer p, params (CatanResource res, int amt)[] cost) =>
        cost.All(c => p.Resources[c.res] >= c.amt);

    private static void SpendResources(CatanPlayer p, params (CatanResource res, int amt)[] cost)
    {
        foreach (var (res, amt) in cost) p.Resources[res] -= amt;
    }

    private static int PipScore(int token) => token switch
    {
        6 or 8 => 5,
        5 or 9 => 4,
        4 or 10 => 3,
        3 or 11 => 2,
        2 or 12 => 1,
        _ => 0
    };

    private static string ResName(CatanResource r) => r switch
    {
        CatanResource.Wood => "🪵 Gỗ",
        CatanResource.Brick => "🧱 Gạch",
        CatanResource.Sheep => "🐑 Cừu",
        CatanResource.Wheat => "🌾 Lúa",
        CatanResource.Ore => "🪨 Đá",
        _ => "🏜️ Sa mạc"
    };

    private static void Shuffle<T>(IList<T> list, Random rng)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static void AppendLog(CatanRoomState state, string msg)
    {
        state.ActionLog.Add(msg);
        if (state.ActionLog.Count > 100) state.ActionLog.RemoveRange(0, state.ActionLog.Count - 100);
    }
}
