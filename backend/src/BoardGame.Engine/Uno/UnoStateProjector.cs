namespace BoardGame.Engine.Uno;

public static class UnoStateProjector
{
    public static UnoPlayerViewState ProjectFor(UnoGameState state, string viewerPlayerId)
    {
        var isPlaying = state.Phase == UnoPhase.Playing;
        var currentTurnPlayerId =
            isPlaying &&
            state.Players.Count > 0 &&
            state.CurrentTurnPlayerIndex >= 0 &&
            state.CurrentTurnPlayerIndex < state.Players.Count
                ? state.Players[state.CurrentTurnPlayerIndex].PlayerId
                : null;

        var players = state.Players.Select(p => new UnoPlayerPublicView(
            p.PlayerId,
            p.DisplayName,
            p.IsHost,
            p.IsBot,
            p.IsConnected,
            p.Hand.Count,
            p.HasCalledUno,
            isPlaying && p.Hand.Count == 1 && !p.HasCalledUno && p.PlayerId != viewerPlayerId,
            currentTurnPlayerId is not null && p.PlayerId == currentTurnPlayerId)).ToList();

        var viewer = state.Players.FirstOrDefault(p => p.PlayerId == viewerPlayerId);
        var myHand = viewer is not null ? viewer.Hand.ToList() : new List<UnoCard>();

        var playableIds = new List<string>();
        if (isPlaying && viewer is not null && currentTurnPlayerId == viewerPlayerId)
        {
            foreach (var card in viewer.Hand)
            {
                if (UnoEngine.CanPlayCard(state, card))
                {
                    playableIds.Add(card.Id);
                }
            }
        }

        var topDiscard = state.DiscardPile.Count > 0 ? state.DiscardPile[^1] : null;

        return new UnoPlayerViewState(
            state.RoomCode,
            state.StateVersion,
            state.Phase.ToString(),
            viewerPlayerId,
            players,
            myHand,
            playableIds,
            state.DrawPile.Count,
            topDiscard,
            state.ActiveColor.ToString(),
            state.Direction,
            state.PendingDrawCount,
            state.HasDrawnThisTurn,
            currentTurnPlayerId,
            state.WinnerPlayerId,
            state.EventLog.ToList());
    }
}
