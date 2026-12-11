using BoardGame.Engine.Models;

namespace BoardGame.Engine.Uno;

public sealed class UnoPlayerState
{
    public string PlayerId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string ReconnectToken { get; set; } = string.Empty;
    public bool IsHost { get; set; }
    public bool IsBot { get; set; }
    public bool IsConnected { get; set; } = true;
    public bool IsEliminated { get; set; }
    public bool HasCalledUno { get; set; }
    public List<UnoCard> Hand { get; set; } = [];
}

public sealed class UnoGameState
{
    public string RoomCode { get; set; } = string.Empty;
    public int StateVersion { get; set; }
    public UnoPhase Phase { get; set; } = UnoPhase.WaitingForPlayers;
    public List<UnoPlayerState> Players { get; set; } = [];

    /// <summary>
    /// Index 0 is the TOP of the draw pile.
    /// </summary>
    public List<UnoCard> DrawPile { get; set; } = [];

    /// <summary>
    /// Last element is the current top discard card.
    /// </summary>
    public List<UnoCard> DiscardPile { get; set; } = [];

    public int CurrentTurnPlayerIndex { get; set; }
    /// <summary>
    /// +1 = clockwise, -1 = counter-clockwise.
    /// </summary>
    public int Direction { get; set; } = 1;
    public UnoColor ActiveColor { get; set; } = UnoColor.Red;
    public int PendingDrawCount { get; set; }
    public int PendingDrawMinTier { get; set; }
    public bool HasDrawnThisTurn { get; set; }
    public HashSet<string> EnabledExpansions { get; set; } = [];
    public bool NoMercyEnabled => EnabledExpansions.Contains("uno-nomercy");
    public string? WinnerPlayerId { get; set; }
    public List<GameEvent> EventLog { get; set; } = [];
    public int NextCardSeq { get; set; } = 1;
    public long NextEventSeq { get; set; } = 1;
}

public sealed record UnoPlayerPublicView(
    string PlayerId,
    string DisplayName,
    bool IsHost,
    bool IsBot,
    bool IsConnected,
    int HandCount,
    bool HasCalledUno,
    bool CanBeCaughtUno,
    bool IsCurrentTurn);

public sealed record UnoPlayerViewState(
    string RoomCode,
    int StateVersion,
    string Phase,
    string ViewerPlayerId,
    IReadOnlyList<UnoPlayerPublicView> Players,
    IReadOnlyList<UnoCard> MyHand,
    IReadOnlyList<string> PlayableCardIds,
    int DrawPileCount,
    UnoCard? TopDiscardCard,
    string ActiveColor,
    int Direction,
    int PendingDrawCount,
    bool HasDrawnThisTurn,
    string? CurrentTurnPlayerId,
    string? WinnerPlayerId,
    IReadOnlyList<GameEvent> EventLog);
