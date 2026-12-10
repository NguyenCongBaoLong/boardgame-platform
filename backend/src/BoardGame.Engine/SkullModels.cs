using System.Text.Json.Serialization;

namespace BoardGame.Engine;

public sealed record SkullActionResult(bool IsOk, string? Error = null)
{
    public static SkullActionResult Ok() => new(true);
    public static SkullActionResult Fail(string error) => new(false, error);
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SkullPhase
{
    WaitingForPlayers,
    InitialPlacement,
    PlacingOrBidding,
    Bidding,
    Revealing,
    ChooseDiscToLose,
    RoundResult,
    GameOver
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SkullDiscType
{
    Flower,
    Skull
}

public sealed class SkullPlacedDisc
{
    public SkullDiscType Type { get; set; }
    public bool IsRevealed { get; set; }
}

public sealed class SkullPlayer
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public int SeatIndex { get; set; }
    public bool IsHost { get; set; }
    public bool IsBot { get; set; }
    public bool IsConnected { get; set; } = true;

    public int Points { get; set; }
    public List<SkullDiscType> TotalDiscs { get; set; } = [];
    public List<SkullDiscType> HandDiscs { get; set; } = [];
    public List<SkullPlacedDisc> Stack { get; set; } = []; // bottom -> top (last element is top)

    public bool HasPassedBid { get; set; }
    public bool IsEliminated => TotalDiscs.Count == 0;
}

public sealed class SkullRoomState
{
    public string RoomCode { get; set; } = string.Empty;
    public SkullPhase Phase { get; set; } = SkullPhase.WaitingForPlayers;
    public List<SkullPlayer> Players { get; set; } = [];

    public int RoundNumber { get; set; } = 1;
    public int CurrentPlayerIndex { get; set; }

    public int CurrentBid { get; set; }
    public string? HighestBidderId { get; set; }
    public int RevealedFlowersCount { get; set; }

    public string? NextRoundStarterId { get; set; }
    public string? LastRoundSummary { get; set; }
    public bool? LastChallengeSucceeded { get; set; }

    public string? WinnerPlayerId { get; set; }
    public string? WinSummary { get; set; }
    public List<string> ActionLog { get; set; } = [];

    public int TotalDiscsOnTable => Players.Sum(p => p.Stack.Count);
}

public sealed record SkullStackSlotDto(
    bool IsRevealed,
    SkullDiscType? Type); // Null when face-down and owned by another player

public sealed record SkullPlayerPublicDto(
    string Id,
    string DisplayName,
    int SeatIndex,
    bool IsHost,
    bool IsBot,
    bool IsConnected,
    bool IsEliminated,
    bool IsCurrentTurn,
    bool IsHighestBidder,
    bool HasPassedBid,
    bool HasPlacedInitial,
    int Points,
    int TotalDiscCount,
    int HandCount,
    IReadOnlyList<SkullStackSlotDto> Stack,
    int UnrevealedCount);

public sealed record SkullPlayerViewDto(
    string RoomCode,
    SkullPhase Phase,
    string ViewerPlayerId,
    int RoundNumber,
    string? CurrentPlayerId,
    bool IsMyTurn,
    int CurrentBid,
    string? HighestBidderId,
    int TotalDiscsOnTable,
    int RevealedFlowersCount,
    int MyFlowersInHand,
    bool MyHasSkullInHand,
    bool MyHasPlacedInitial,
    bool MustRevealOwnStackFirst,
    int MyTotalFlowers,
    bool MyHasTotalSkull,
    string? LastRoundSummary,
    bool? LastChallengeSucceeded,
    IReadOnlyList<SkullPlayerPublicDto> Players,
    string? WinnerPlayerId,
    string? WinSummary,
    IReadOnlyList<string> ActionLog);
