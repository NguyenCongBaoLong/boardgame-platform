using BoardGame.Engine.Cards;
using BoardGame.Engine.Models;

namespace BoardGame.Engine.Projection;

public static class GameStateProjector
{
    public static PlayerViewState ProjectFor(GameState state, string viewerPlayerId)
    {
        var currentTurnPlayerId =
            state.Phase != GamePhase.WaitingForPlayers &&
            state.Players.Count > 0 &&
            state.CurrentTurnPlayerIndex >= 0 &&
            state.CurrentTurnPlayerIndex < state.Players.Count
                ? state.Players[state.CurrentTurnPlayerIndex].PlayerId
                : null;

        var players = state.Players
            .Select(p => new PlayerPublicView(
                p.PlayerId,
                p.DisplayName,
                p.IsHost,
                p.IsBot,
                p.IsAlive,
                p.IsConnected,
                p.Hand.Count,
                currentTurnPlayerId is not null && p.PlayerId == currentTurnPlayerId))
            .ToList();

        var viewer = state.Players.FirstOrDefault(p => p.PlayerId == viewerPlayerId);
        var myHand = viewer is not null
            ? viewer.Hand.ToList()
            : new List<Card>();

        PendingActionView? pendingActionView = null;
        IReadOnlyList<Card>? selectableDiscardCards = null;
        if (state.PendingAction is { } pa)
        {
            var canViewerReactNope =
                state.Phase == GamePhase.ReactionWindowNope &&
                viewer is { IsAlive: true } &&
                pa.LastReactionActorPlayerId != viewerPlayerId;

            pendingActionView = new PendingActionView(
                pa.Kind.ToString(),
                pa.ActorPlayerId,
                pa.TargetPlayerId,
                pa.PlayedCards.ToList(),
                pa.NopeCount,
                pa.ReactionDeadlineUtc,
                canViewerReactNope,
                pa.PassedNopePlayerIds.Contains(viewerPlayerId),
                pa.IsWaitingForTargetSelection,
                pa.IsWaitingForFavorCard,
                pa.IsWaitingForThreeOfAKindChoice,
                pa.IsWaitingForDiscardPick);

            if (pa.IsWaitingForDiscardPick && pa.ActorPlayerId == viewerPlayerId)
            {
                selectableDiscardCards = ExplodingKittensEngine.GetEligibleDiscardCards(state, pa);
            }
        }

        IReadOnlyList<Card>? peekCards =
            state.PeekPlayerId == viewerPlayerId && state.PeekCards.Count > 0
                ? state.PeekCards.ToList()
                : null;

        var topDiscard = state.DiscardPile.Count > 0
            ? state.DiscardPile[^1]
            : null;

        return new PlayerViewState(
            state.RoomCode,
            state.StateVersion,
            state.Phase.ToString(),
            viewerPlayerId,
            players,
            myHand,
            state.DrawPile.Count,
            state.ImplodingKittenFaceUp && state.DrawPile.Count > 0 && state.DrawPile[0].Type == CardType.ImplodingKitten,
            topDiscard,
            state.DiscardPile.Count,
            selectableDiscardCards,
            currentTurnPlayerId,
            state.RemainingDrawsForCurrentTurn,
            pendingActionView,
            state.DefusingPlayerId,
            peekCards,
            state.WinnerPlayerId,
            state.EventLog.ToList());
    }
}
