using System.Text.Json.Serialization;

namespace BoardGame.Engine;

public sealed record SideEffectsActionResult(bool IsOk, string? Error = null)
{
    public static SideEffectsActionResult Ok() => new(true);
    public static SideEffectsActionResult Fail(string error) => new(false, error);
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SideEffectsPhase
{
    WaitingForPlayers,
    PlayerTurn,
    DiscardExcess,
    GameOver
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DisorderKind
{
    Psychosis,        // Sự điên loạn (4)
    Anorexia,         // Chứng biếng ăn (4) — không có thuốc, chỉ trị bằng Liệu pháp!
    SuicidalThoughts, // Suy nghĩ tự tử (5)
    Tremors,          // Rung giật (5)
    Impotence,        // Yếu sinh lý (5)
    Gambling,         // Nghiện cờ bạc (5)
    Anxiety,          // Lo âu (5)
    Depression,       // Trầm cảm (5)
    // Booster Shot Expansion Disorders
    Insomnia,         // Mất ngủ (4)
    Paranoia,         // Hoang tưởng (4)
    Obsession         // Ám ảnh cưỡng chế (4)
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SideEffectsCardKind
{
    Disorder,
    Drug,
    Therapy,       // Liệu pháp (5)
    Episode,       // Cơn bộc phát / Tập phim (10)
    Misdiagnosis,  // Chẩn đoán sai (3)
    HighTolerance, // Kháng thuốc cao (3)
    // Booster Shot Expansion Actions
    SecondOpinion, // Ý kiến thứ hai: rút ngay 3 lá (3)
    Overdose       // Quá liều: gỡ 1 thuốc & ép đối thủ bỏ 1 lá (3)
}

public sealed class SideEffectsTradeOffer
{
    public string Id { get; set; } = string.Empty;
    public string FromPlayerId { get; set; } = string.Empty;
    public string ToPlayerId { get; set; } = string.Empty;
    public string OfferedCardId { get; set; } = string.Empty;
}

public sealed record SideEffectsTradeOfferDto(
    string Id,
    string FromPlayerId,
    string FromPlayerName,
    string ToPlayerId,
    string ToPlayerName,
    SideEffectsCard OfferedCard);

public sealed record SideEffectsCard(
    string Id,
    SideEffectsCardKind Kind,
    string Name,
    DisorderKind? DisorderType,
    IReadOnlyList<DisorderKind> TreatsDisorders,
    bool TreatsAnyDisorder,
    IReadOnlyList<DisorderKind> SideEffects);

public sealed class PsycheSlot
{
    public string DisorderCardId { get; set; } = string.Empty;
    public DisorderKind Disorder { get; set; }
    public SideEffectsCard? AttachedDrug { get; set; }
    public bool IsTreated => AttachedDrug is not null;
}

public sealed class SideEffectsPlayer
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public int SeatIndex { get; set; }
    public bool IsHost { get; set; }
    public bool IsBot { get; set; }
    public bool IsConnected { get; set; } = true;

    public List<PsycheSlot> Psyche { get; set; } = [];
    public List<SideEffectsCard> Hand { get; set; } = [];

    public int UntreatedCount => Psyche.Count(s => !s.IsTreated);

    public HashSet<DisorderKind> ExposedSideEffects =>
        Psyche
            .Where(s => s.AttachedDrug is not null)
            .SelectMany(s => s.AttachedDrug!.SideEffects)
            .ToHashSet();
}

public sealed class SideEffectsRoomState
{
    public string RoomCode { get; set; } = string.Empty;
    public SideEffectsPhase Phase { get; set; } = SideEffectsPhase.WaitingForPlayers;
    public List<SideEffectsPlayer> Players { get; set; } = [];
    public int CurrentPlayerIndex { get; set; }
    public int TurnNumber { get; set; } = 1;
    public int PlaysRemaining { get; set; } = 2;

    public List<SideEffectsCard> DrawPile { get; set; } = [];
    public List<SideEffectsCard> DiscardPile { get; set; } = [];
    public List<SideEffectsTradeOffer> PendingTrades { get; set; } = [];
    public HashSet<string> EnabledExpansions { get; set; } = [];
    public bool BoosterShotEnabled => EnabledExpansions.Contains("se-booster");

    public string? WinnerPlayerId { get; set; }
    public string? WinSummary { get; set; }
    public List<string> ActionLog { get; set; } = [];
}

public sealed record PsycheSlotDto(
    string DisorderCardId,
    DisorderKind Disorder,
    bool IsTreated,
    SideEffectsCard? AttachedDrug);

public sealed record SideEffectsPlayerPublicDto(
    string Id,
    string DisplayName,
    int SeatIndex,
    bool IsHost,
    bool IsBot,
    bool IsConnected,
    bool IsCurrentTurn,
    int HandCount,
    int UntreatedCount,
    IReadOnlyList<PsycheSlotDto> Psyche,
    IReadOnlyList<DisorderKind> ExposedSideEffects);

public sealed record SideEffectsPlayerViewDto(
    string RoomCode,
    SideEffectsPhase Phase,
    string ViewerPlayerId,
    string? CurrentPlayerId,
    bool IsMyTurn,
    int TurnNumber,
    int PlaysRemaining,
    int ExcessCardsToDiscard,
    int DrawPileCount,
    int DiscardPileCount,
    IReadOnlyList<SideEffectsCard> MyHand,
    IReadOnlyList<SideEffectsPlayerPublicDto> Players,
    IReadOnlyList<SideEffectsTradeOfferDto> IncomingTrades,
    IReadOnlyList<SideEffectsTradeOfferDto> OutgoingTrades,
    string? WinnerPlayerId,
    string? WinSummary,
    IReadOnlyList<string> ActionLog);
