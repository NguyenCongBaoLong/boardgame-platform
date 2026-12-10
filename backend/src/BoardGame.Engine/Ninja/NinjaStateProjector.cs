namespace BoardGame.Engine.Ninja;

public static class NinjaStateProjector
{
    public static NinjaPlayerViewState ProjectFor(NinjaGameState state, string viewerPlayerId)
    {
        var isStarted = state.Phase != NinjaPhase.WaitingForPlayers;
        var revealAll = state.Phase is NinjaPhase.RoundReveal or NinjaPhase.GameOver;
        var viewer = state.Players.FirstOrDefault(p => p.PlayerId == viewerPlayerId);

        var players = state.Players.Select(p =>
        {
            HouseCard? revealed = null;
            if (isStarted && (revealAll || p.IsHousePubliclyRevealed || p.PlayerId == viewerPlayerId))
            {
                revealed = p.HouseCard;
            }

            var intel = viewer?.KnownIntel.LastOrDefault(i => i.TargetPlayerId == p.PlayerId);

            return new NinjaPlayerPublicView(
                p.PlayerId,
                p.DisplayName,
                p.IsHost,
                p.IsBot,
                p.IsConnected,
                p.IsAlive,
                p.HonorPoints,
                revealed,
                intel,
                p.Hand.Count,
                p.HasSubmittedDraft,
                state.ActiveNightPlayerId == p.PlayerId);
        }).ToList();

        ShinobiDecisionView? shinobiView = null;
        if (state.Phase == NinjaPhase.ShinobiDecision && state.ShinobiPending is { } sp)
        {
            shinobiView = new ShinobiDecisionView(
                sp.ActorPlayerId,
                sp.TargetPlayerId,
                sp.ActorPlayerId == viewerPlayerId ? sp.TargetHouse : null);
        }

        return new NinjaPlayerViewState(
            state.RoomCode,
            state.StateVersion,
            state.RoundNumber,
            state.Phase.ToString(),
            state.CurrentNightStep.ToString(),
            state.ActiveNightPlayerId,
            viewerPlayerId,
            isStarted && viewer is not null ? viewer.HouseCard : null,
            players,
            viewer is not null ? viewer.DraftPack.ToList() : [],
            viewer is not null ? viewer.Hand.ToList() : [],
            viewer?.HasSubmittedDraft ?? false,
            shinobiView,
            state.LastRoundSummary,
            state.WinnerPlayerIds.ToList(),
            state.EventLog.ToList());
    }
}
