using BoardGame.Engine.Models;

namespace BoardGame.Engine.Nana;

public enum NanaPhase
{
    WaitingForPlayers,
    Playing,
    MismatchPause,
    GameOver
}

public sealed record NanaCard(string Id, int Number);

public sealed class NanaCenterSlot
{
    public int SlotIndex { get; set; }
    public NanaCard? Card { get; set; }
}

public sealed class NanaRevealedCard
{
    public NanaCard Card { get; set; } = new(string.Empty, 0);
    public string SourceType { get; set; } = "Center"; // "Center" or "Player"
    public int? CenterSlotIndex { get; set; }
    public string? SourcePlayerId { get; set; }
    public bool? WasHighest { get; set; }
}

public sealed class NanaPlayerState
{
    public string PlayerId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string ReconnectToken { get; set; } = string.Empty;
    public bool IsHost { get; set; }
    public bool IsBot { get; set; }
    public bool IsConnected { get; set; } = true;
    /// <summary>
    /// Always sorted ascending (smallest at index 0, largest at last index).
    /// </summary>
    public List<NanaCard> Hand { get; set; } = [];
    public List<int> CollectedTrios { get; set; } = [];
}

public sealed class NanaGameState
{
    public string RoomCode { get; set; } = string.Empty;
    public int StateVersion { get; set; }
    public NanaPhase Phase { get; set; } = NanaPhase.WaitingForPlayers;
    public List<NanaPlayerState> Players { get; set; } = [];
    public List<NanaCenterSlot> CenterSlots { get; set; } = [];
    public int CurrentTurnPlayerIndex { get; set; }
    public List<NanaRevealedCard> RevealedThisTurn { get; set; } = [];
    public string? WinnerPlayerId { get; set; }
    public string? WinReason { get; set; }
    public List<GameEvent> EventLog { get; set; } = [];
    public int NextCardSeq { get; set; } = 1;
    public long NextEventSeq { get; set; } = 1;
}

public sealed record NanaCenterSlotView(
    int SlotIndex,
    bool HasCard,
    NanaCard? RevealedCard);

public sealed record NanaPlayerPublicView(
    string PlayerId,
    string DisplayName,
    bool IsHost,
    bool IsBot,
    bool IsConnected,
    int HandCount,
    int UnrevealedHandCount,
    IReadOnlyList<int> CollectedTrios,
    bool IsCurrentTurn);

public sealed record NanaPlayerViewState(
    string RoomCode,
    int StateVersion,
    string Phase,
    string ViewerPlayerId,
    IReadOnlyList<NanaPlayerPublicView> Players,
    IReadOnlyList<NanaCard> MyHand,
    IReadOnlyList<string> MyRevealedCardIds,
    IReadOnlyList<NanaCenterSlotView> CenterSlots,
    IReadOnlyList<NanaRevealedCard> RevealedThisTurn,
    string? CurrentTurnPlayerId,
    string? WinnerPlayerId,
    string? WinReason,
    IReadOnlyList<GameEvent> EventLog);
