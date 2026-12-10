namespace BoardGame.Engine.Nana;

public static class NanaStateProjector
{
    public static NanaPlayerViewState ProjectFor(NanaGameState state, string viewerPlayerId)
    {
        var isActive = state.Phase is NanaPhase.Playing or NanaPhase.MismatchPause;
        var currentTurnPlayerId =
            isActive &&
            state.Players.Count > 0 &&
            state.CurrentTurnPlayerIndex >= 0 &&
            state.CurrentTurnPlayerIndex < state.Players.Count
                ? state.Players[state.CurrentTurnPlayerIndex].PlayerId
                : null;

        var revealedCardIds = state.RevealedThisTurn
            .Select(r => r.Card.Id)
            .ToHashSet();

        var players = state.Players.Select(p =>
        {
            var unrevealedCount = p.Hand.Count(c => !revealedCardIds.Contains(c.Id));
            return new NanaPlayerPublicView(
                p.PlayerId,
                p.DisplayName,
                p.IsHost,
                p.IsBot,
                p.IsConnected,
                p.Hand.Count,
                unrevealedCount,
                p.CollectedTrios.ToList(),
                currentTurnPlayerId is not null && p.PlayerId == currentTurnPlayerId);
        }).ToList();

        var viewer = state.Players.FirstOrDefault(p => p.PlayerId == viewerPlayerId);
        var myHand = viewer is not null ? viewer.Hand.ToList() : new List<NanaCard>();
        var myRevealedIds = myHand
            .Where(c => revealedCardIds.Contains(c.Id))
            .Select(c => c.Id)
            .ToList();

        var centerViews = state.CenterSlots.Select(slot =>
        {
            var rev = state.RevealedThisTurn.FirstOrDefault(r =>
                r.SourceType == "Center" && r.CenterSlotIndex == slot.SlotIndex);
            return new NanaCenterSlotView(
                slot.SlotIndex,
                slot.Card is not null,
                rev?.Card);
        }).ToList();

        return new NanaPlayerViewState(
            state.RoomCode,
            state.StateVersion,
            state.Phase.ToString(),
            viewerPlayerId,
            players,
            myHand,
            myRevealedIds,
            centerViews,
            state.RevealedThisTurn.ToList(),
            currentTurnPlayerId,
            state.WinnerPlayerId,
            state.WinReason,
            state.EventLog.ToList());
    }
}
