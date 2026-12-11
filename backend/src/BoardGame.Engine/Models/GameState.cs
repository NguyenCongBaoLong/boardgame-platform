using BoardGame.Engine.Cards;

namespace BoardGame.Engine.Models;

public sealed class GameState
{
    public string RoomCode { get; set; } = string.Empty;
    public int StateVersion { get; set; }
    public GamePhase Phase { get; set; } = GamePhase.WaitingForPlayers;
    public List<PlayerState> Players { get; set; } = [];

    /// <summary>
    /// Index 0 is the TOP of the draw pile.
    /// </summary>
    public List<Card> DrawPile { get; set; } = [];

    /// <summary>
    /// Last element is the most recently discarded card.
    /// </summary>
    public List<Card> DiscardPile { get; set; } = [];

    public int CurrentTurnPlayerIndex { get; set; }
    public int TurnDirection { get; set; } = 1;
    public int RemainingDrawsForCurrentTurn { get; set; } = 1;
    public HashSet<string> EnabledExpansions { get; set; } = [];
    public bool ImplodingKittenFaceUp { get; set; }
    public PendingAction? PendingAction { get; set; }
    public Card? PendingExplodingKitten { get; set; }
    public string? DefusingPlayerId { get; set; }
    public string? PeekPlayerId { get; set; }
    public List<Card> PeekCards { get; set; } = [];
    public string? WinnerPlayerId { get; set; }
    public List<GameEvent> EventLog { get; set; } = [];
    public int NextCardSeq { get; set; } = 1;
    public long NextEventSeq { get; set; } = 1;
}
