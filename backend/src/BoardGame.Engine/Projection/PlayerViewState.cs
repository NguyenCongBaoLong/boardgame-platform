using BoardGame.Engine.Cards;
using BoardGame.Engine.Models;

namespace BoardGame.Engine.Projection;

public sealed record PlayerPublicView(
    string PlayerId,
    string DisplayName,
    bool IsHost,
    bool IsBot,
    bool IsAlive,
    bool IsConnected,
    int HandCount,
    bool IsCurrentTurn);

public sealed record PendingActionView(
    string Kind,
    string ActorPlayerId,
    string? TargetPlayerId,
    IReadOnlyList<Card> PlayedCards,
    int NopeCount,
    DateTimeOffset? ReactionDeadlineUtc,
    bool CanViewerReactNope,
    bool HasViewerPassedNope,
    bool IsWaitingForTargetSelection,
    bool IsWaitingForFavorCard,
    bool IsWaitingForThreeOfAKindChoice,
    bool IsWaitingForDiscardPick);

public sealed record PlayerViewState(
    string RoomCode,
    int StateVersion,
    string Phase,
    string ViewerPlayerId,
    IReadOnlyList<PlayerPublicView> Players,
    IReadOnlyList<Card> MyHand,
    int DrawPileCount,
    bool IsTopCardFaceUpImplodingKitten,
    Card? TopDiscardCard,
    int DiscardPileCount,
    IReadOnlyList<Card>? SelectableDiscardCards,
    string? CurrentTurnPlayerId,
    int RemainingDrawsForCurrentTurn,
    PendingActionView? PendingAction,
    string? DefusingPlayerId,
    IReadOnlyList<Card>? PeekCards,
    string? WinnerPlayerId,
    IReadOnlyList<GameEvent> EventLog);
