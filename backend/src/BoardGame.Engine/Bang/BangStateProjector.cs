namespace BoardGame.Engine.Bang;

public static class BangStateProjector
{
    public static BangPlayerViewState ProjectFor(BangGameState state, string viewerPlayerId)
    {
        var currentTurnPlayerId =
            state.Phase != BangPhase.WaitingForPlayers &&
            state.Players.Count > 0 &&
            state.CurrentTurnPlayerIndex >= 0 &&
            state.CurrentTurnPlayerIndex < state.Players.Count
                ? state.Players[state.CurrentTurnPlayerIndex].PlayerId
                : null;

        var viewer = state.Players.FirstOrDefault(p => p.PlayerId == viewerPlayerId);
        var isStarted = state.Phase != BangPhase.WaitingForPlayers;

        var players = state.Players.Select(p =>
        {
            var charInfo = BangCatalog.Characters[p.Character];
            string? revealedRole = null;
            if (isStarted &&
                (p.Role == BangRole.Sheriff ||
                 !p.IsAlive ||
                 state.Phase == BangPhase.GameOver ||
                 p.PlayerId == viewerPlayerId))
            {
                revealedRole = p.Role.ToString();
            }

            int? distance = null;
            if (isStarted && viewer is { IsAlive: true } && p.IsAlive && p.PlayerId != viewerPlayerId)
            {
                distance = BangEngine.CalculateDistance(state, viewerPlayerId, p.PlayerId);
            }

            return new BangPlayerPublicView(
                p.PlayerId,
                p.DisplayName,
                p.IsHost,
                p.IsBot,
                p.IsConnected,
                p.IsAlive,
                revealedRole,
                p.Character.ToString(),
                charInfo.Name,
                charInfo.AbilityText,
                p.Hp,
                p.MaxHp,
                p.Hand.Count,
                p.Weapon,
                p.Equipment.ToList(),
                currentTurnPlayerId is not null && p.PlayerId == currentTurnPlayerId,
                distance);
        }).ToList();

        var myHand = viewer is not null ? viewer.Hand.ToList() : new List<BangCard>();
        var myRole = isStarted && viewer is not null ? viewer.Role.ToString() : null;
        var weaponRange = BangCatalog.GetWeaponRange(viewer?.Weapon?.Type);
        var unlimitedBangs = viewer is not null &&
            (viewer.Character == BangCharacterId.WillyTheKid ||
             viewer.Weapon?.Type == BangCardType.Volcanic);

        BangPendingResponseView? pendingView = null;
        if (state.PendingResponse is { } pr)
        {
            var target = state.Players.FirstOrDefault(p => p.PlayerId == pr.TargetPlayerId);
            var maxBarrelChecks = target is null
                ? 0
                : (target.Character == BangCharacterId.Jourdonnais ? 1 : 0) +
                  (target.Equipment.Any(e => e.Type == BangCardType.Barrel) ? 1 : 0);
            var canUseBarrel =
                pr.TargetPlayerId == viewerPlayerId &&
                pr.BarrelChecksUsed < maxBarrelChecks &&
                pr.Kind is BangResponseKind.BangAttack or BangResponseKind.GatlingAttack;

            pendingView = new BangPendingResponseView(
                pr.Kind.ToString(),
                pr.SourcePlayerId,
                pr.TargetPlayerId,
                pr.RequiredMissedCount,
                pr.MissedPlayedSoFar,
                canUseBarrel);
        }

        BangGeneralStoreView? storeView = null;
        if (state.GeneralStore is { } gs)
        {
            storeView = new BangGeneralStoreView(
                gs.OfferedCards.ToList(),
                gs.PickingOrderPlayerIds.FirstOrDefault());
        }

        var topDiscard = state.DiscardPile.Count > 0 ? state.DiscardPile[^1] : null;

        IReadOnlyList<BangCharacterOptionView>? myChoices = null;
        var waitingPickCount = 0;
        if (state.Phase == BangPhase.ChoosingCharacter)
        {
            waitingPickCount = state.Players.Count(p => !p.HasChosenCharacter);
            if (viewer is not null && !viewer.HasChosenCharacter && viewer.CharacterChoices.Count > 0)
            {
                myChoices = viewer.CharacterChoices
                    .Select(c =>
                    {
                        var info = BangCatalog.Characters[c];
                        return new BangCharacterOptionView(c.ToString(), info.Name, info.BaseHp, info.AbilityText);
                    })
                    .ToList();
            }
        }

        return new BangPlayerViewState(
            state.RoomCode,
            state.StateVersion,
            state.Phase.ToString(),
            viewerPlayerId,
            myRole,
            myChoices,
            waitingPickCount,
            players,
            myHand,
            weaponRange,
            state.BangsPlayedThisTurn,
            unlimitedBangs,
            state.DrawPile.Count,
            topDiscard,
            state.DiscardPile.Count,
            currentTurnPlayerId,
            pendingView,
            storeView,
            state.WinningTeam,
            state.EventLog.ToList());
    }
}
