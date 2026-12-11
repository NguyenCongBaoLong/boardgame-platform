using System.Text.Json.Serialization;

namespace BoardGame.Engine;

public sealed record SplendorActionResult(bool IsOk, string? Error = null)
{
    public static SplendorActionResult Ok() => new(true);
    public static SplendorActionResult Fail(string error) => new(false, error);
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SplendorPhase
{
    WaitingForPlayers,
    PlayerTurn,
    DiscardExcessTokens,
    ChooseNoble,
    GameOver
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SplendorGem
{
    White,  // Diamond
    Blue,   // Sapphire
    Green,  // Emerald
    Red,    // Ruby
    Black,  // Onyx
    Gold    // Wild Joker
}

public sealed record SplendorCard(
    string Id,
    int Tier, // 1, 2, or 3
    SplendorGem BonusGem,
    int Points,
    int CostWhite,
    int CostBlue,
    int CostGreen,
    int CostRed,
    int CostBlack)
{
    public int GetCost(SplendorGem gem) => gem switch
    {
        SplendorGem.White => CostWhite,
        SplendorGem.Blue => CostBlue,
        SplendorGem.Green => CostGreen,
        SplendorGem.Red => CostRed,
        SplendorGem.Black => CostBlack,
        _ => 0
    };
}

public sealed record SplendorNoble(
    string Id,
    string Name,
    int Points,
    int ReqWhite,
    int ReqBlue,
    int ReqGreen,
    int ReqRed,
    int ReqBlack)
{
    public int GetReq(SplendorGem gem) => gem switch
    {
        SplendorGem.White => ReqWhite,
        SplendorGem.Blue => ReqBlue,
        SplendorGem.Green => ReqGreen,
        SplendorGem.Red => ReqRed,
        SplendorGem.Black => ReqBlack,
        _ => 0
    };
}

public sealed record SplendorCity(
    string Id,
    string Name,
    int ReqPoints,
    int ReqWhite,
    int ReqBlue,
    int ReqGreen,
    int ReqRed,
    int ReqBlack)
{
    public int GetReq(SplendorGem gem) => gem switch
    {
        SplendorGem.White => ReqWhite,
        SplendorGem.Blue => ReqBlue,
        SplendorGem.Green => ReqGreen,
        SplendorGem.Red => ReqRed,
        SplendorGem.Black => ReqBlack,
        _ => 0
    };
}

public sealed class SplendorReservedEntry
{
    public SplendorCard Card { get; set; } = null!;
    public bool IsBlind { get; set; }
}

public sealed class SplendorPlayer
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public int SeatIndex { get; set; }
    public bool IsHost { get; set; }
    public bool IsBot { get; set; }
    public bool IsConnected { get; set; } = true;

    public Dictionary<SplendorGem, int> Tokens { get; set; } = CreateEmptyTokenMap();
    public List<SplendorCard> PurchasedCards { get; set; } = [];
    public List<SplendorReservedEntry> ReservedCards { get; set; } = [];
    public List<SplendorNoble> Nobles { get; set; } = [];
    public SplendorCity? ClaimedCity { get; set; }

    public int TotalTokens => Tokens.Values.Sum();

    public int PrestigePoints =>
        PurchasedCards.Sum(c => c.Points) + Nobles.Sum(n => n.Points);

    public Dictionary<SplendorGem, int> GetBonuses()
    {
        var map = new Dictionary<SplendorGem, int>
        {
            [SplendorGem.White] = 0,
            [SplendorGem.Blue] = 0,
            [SplendorGem.Green] = 0,
            [SplendorGem.Red] = 0,
            [SplendorGem.Black] = 0
        };
        foreach (var c in PurchasedCards)
        {
            if (map.ContainsKey(c.BonusGem)) map[c.BonusGem]++;
        }
        return map;
    }

    public static Dictionary<SplendorGem, int> CreateEmptyTokenMap() => new()
    {
        [SplendorGem.White] = 0,
        [SplendorGem.Blue] = 0,
        [SplendorGem.Green] = 0,
        [SplendorGem.Red] = 0,
        [SplendorGem.Black] = 0,
        [SplendorGem.Gold] = 0
    };
}

public sealed class SplendorRoomState
{
    public string RoomCode { get; set; } = string.Empty;
    public SplendorPhase Phase { get; set; } = SplendorPhase.WaitingForPlayers;
    public List<SplendorPlayer> Players { get; set; } = [];
    public int CurrentPlayerIndex { get; set; }
    public int TurnNumber { get; set; } = 1;

    public Dictionary<SplendorGem, int> Bank { get; set; } = SplendorPlayer.CreateEmptyTokenMap();
    public List<SplendorCard> DeckTier1 { get; set; } = [];
    public List<SplendorCard> DeckTier2 { get; set; } = [];
    public List<SplendorCard> DeckTier3 { get; set; } = [];

    public List<SplendorCard?> MarketTier1 { get; set; } = [null, null, null, null];
    public List<SplendorCard?> MarketTier2 { get; set; } = [null, null, null, null];
    public List<SplendorCard?> MarketTier3 { get; set; } = [null, null, null, null];

    public List<SplendorNoble> AvailableNobles { get; set; } = [];
    public List<string> PendingNobleIds { get; set; } = [];
    public HashSet<string> EnabledExpansions { get; set; } = [];
    public bool CitiesEnabled => EnabledExpansions.Contains("splendor-cities");
    public List<SplendorCity> AvailableCities { get; set; } = [];

    public bool IsFinalRound { get; set; }
    public string? WinnerPlayerId { get; set; }
    public string? WinSummary { get; set; }
    public List<string> ActionLog { get; set; } = [];
}

public sealed record SplendorReservedViewDto(
    string CardId,
    int Tier,
    bool IsBlindHidden,
    SplendorCard? Card,
    bool CanAfford);

public sealed record SplendorMarketCardDto(
    SplendorCard? Card,
    bool CanAfford);

public sealed record SplendorPlayerPublicDto(
    string Id,
    string DisplayName,
    int SeatIndex,
    bool IsHost,
    bool IsBot,
    bool IsConnected,
    bool IsCurrentTurn,
    int PrestigePoints,
    int PurchasedCount,
    int TotalTokens,
    Dictionary<SplendorGem, int> Tokens,
    Dictionary<SplendorGem, int> Bonuses,
    IReadOnlyList<SplendorReservedViewDto> ReservedCards,
    IReadOnlyList<SplendorNoble> Nobles,
    SplendorCity? ClaimedCity);

public sealed record SplendorPlayerViewDto(
    string RoomCode,
    SplendorPhase Phase,
    string ViewerPlayerId,
    string? CurrentPlayerId,
    bool IsMyTurn,
    int TurnNumber,
    bool IsFinalRound,
    int ExcessTokensToDiscard,
    Dictionary<SplendorGem, int> Bank,
    int DeckTier1Count,
    int DeckTier2Count,
    int DeckTier3Count,
    IReadOnlyList<SplendorMarketCardDto> MarketTier1,
    IReadOnlyList<SplendorMarketCardDto> MarketTier2,
    IReadOnlyList<SplendorMarketCardDto> MarketTier3,
    bool CitiesEnabled,
    IReadOnlyList<SplendorCity> AvailableCities,
    IReadOnlyList<SplendorNoble> AvailableNobles,
    IReadOnlyList<SplendorNoble> PendingChoiceNobles,
    IReadOnlyList<SplendorPlayerPublicDto> Players,
    string? WinnerPlayerId,
    string? WinSummary,
    IReadOnlyList<string> ActionLog);
