using BoardGame.Engine.Cards;

namespace BoardGame.Engine.Models;

public enum PendingActionKind
{
    Skip,
    Attack,
    Shuffle,
    SeeTheFuture,
    Favor,
    TwoOfAKindSteal,
    ThreeOfAKindDemand,
    FiveDifferentPickDiscard,
    Reverse,
    DrawFromTheBottom,
    SuperSkip,
    SwapTopAndBottom,
    SeeTheFuture5x
}

public sealed class PendingAction
{
    public PendingActionKind Kind { get; set; }
    public string ActorPlayerId { get; set; } = string.Empty;
    public string LastReactionActorPlayerId { get; set; } = string.Empty;
    public string? TargetPlayerId { get; set; }
    public List<Card> PlayedCards { get; set; } = [];
    public int NopeCount { get; set; }
    public HashSet<string> PassedNopePlayerIds { get; set; } = [];
    public DateTimeOffset? ReactionDeadlineUtc { get; set; }
    public bool IsWaitingForTargetSelection { get; set; }
    public bool IsWaitingForFavorCard { get; set; }
    public bool IsWaitingForThreeOfAKindChoice { get; set; }
    public bool IsWaitingForDiscardPick { get; set; }
}
