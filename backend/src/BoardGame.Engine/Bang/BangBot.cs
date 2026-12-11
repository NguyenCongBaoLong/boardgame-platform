using BoardGame.Engine.Models;

namespace BoardGame.Engine.Bang;

public static class BangBot
{
    public static bool NeedsBotAction(BangGameState state)
    {
        return state.Phase switch
        {
            BangPhase.PendingResponse => state.PendingResponse is { } pr &&
                state.Players.Any(p => p.PlayerId == pr.TargetPlayerId && p.IsBot && p.IsAlive),

            BangPhase.PendingGeneralStore => state.GeneralStore is { } gs &&
                gs.PickingOrderPlayerIds.Count > 0 &&
                state.Players.Any(p => p.PlayerId == gs.PickingOrderPlayerIds[0] && p.IsBot && p.IsAlive),

            BangPhase.TurnPlay or BangPhase.TurnDiscard =>
                state.Players.Count > 0 &&
                state.CurrentTurnPlayerIndex >= 0 &&
                state.CurrentTurnPlayerIndex < state.Players.Count &&
                state.Players[state.CurrentTurnPlayerIndex] is { IsAlive: true, IsBot: true },

            _ => false
        };
    }

    public static EngineResult? ExecuteOneBotStep(
        BangEngine engine,
        BangGameState state)
    {
        switch (state.Phase)
        {
            case BangPhase.PendingResponse when state.PendingResponse is { } pr:
            {
                var bot = state.Players.FirstOrDefault(p => p.PlayerId == pr.TargetPlayerId && p.IsBot && p.IsAlive);
                if (bot is null) return null;

                var isCalamity = bot.Character == BangCharacterId.CalamityJanet;

                if (pr.Kind is BangResponseKind.BangAttack or BangResponseKind.GatlingAttack)
                {
                    var maxBarrelChecks =
                        (bot.Character == BangCharacterId.Jourdonnais ? 1 : 0) +
                        (bot.Equipment.Any(e => e.Type == BangCardType.Barrel) ? 1 : 0);
                    if (pr.BarrelChecksUsed < maxBarrelChecks)
                    {
                        return engine.RespondUseBarrel(state, bot.PlayerId);
                    }

                    var dodge = bot.Hand.FirstOrDefault(c =>
                        c.Type == BangCardType.Dodge ||
                        c.Type == BangCardType.Missed ||
                        (isCalamity && c.Type == BangCardType.Bang) ||
                        bot.Character == BangCharacterId.ElenaFuente);
                    if (dodge is not null)
                    {
                        return engine.RespondPlayCard(state, bot.PlayerId, dodge.Id);
                    }

                    return engine.RespondTakeHit(state, bot.PlayerId);
                }

                // Indians or Duel
                var counter = bot.Hand.FirstOrDefault(c =>
                    c.Type == BangCardType.Bang || (isCalamity && c.Type == BangCardType.Missed));
                if (counter is not null)
                {
                    return engine.RespondPlayCard(state, bot.PlayerId, counter.Id);
                }

                return engine.RespondTakeHit(state, bot.PlayerId);
            }

            case BangPhase.PendingGeneralStore when state.GeneralStore is { } gs:
            {
                if (gs.PickingOrderPlayerIds.Count == 0 || gs.OfferedCards.Count == 0) return null;
                var pickerId = gs.PickingOrderPlayerIds[0];
                var bot = state.Players.FirstOrDefault(p => p.PlayerId == pickerId && p.IsBot && p.IsAlive);
                if (bot is null) return null;

                var best = gs.OfferedCards.OrderByDescending(CardPriority).First();
                return engine.PickGeneralStoreCard(state, bot.PlayerId, best.Id);
            }

            case BangPhase.TurnDiscard:
            {
                var bot = state.Players[state.CurrentTurnPlayerIndex];
                if (!bot.IsBot || !bot.IsAlive || bot.Hand.Count == 0) return null;

                var worst = bot.Hand.OrderBy(CardPriority).First();
                return engine.DiscardCard(state, bot.PlayerId, worst.Id);
            }

            case BangPhase.TurnPlay:
            {
                var bot = state.Players[state.CurrentTurnPlayerIndex];
                if (!bot.IsBot || !bot.IsAlive) return null;

                // 1. Draw cards first (Wells Fargo / Stagecoach / General Store)
                var drawCard = bot.Hand.FirstOrDefault(c =>
                    c.Type is BangCardType.WellsFargo or BangCardType.Stagecoach or BangCardType.GeneralStore);
                if (drawCard is not null)
                {
                    return engine.PlayCard(state, bot.PlayerId, drawCard.Id);
                }

                // 2. Heal with Beer / Saloon if injured
                if (bot.Hp < bot.MaxHp)
                {
                    if (state.Players.Count(p => p.IsAlive) > 2)
                    {
                        var beer = bot.Hand.FirstOrDefault(c => c.Type == BangCardType.Beer);
                        if (beer is not null) return engine.PlayCard(state, bot.PlayerId, beer.Id);
                    }

                    var saloon = bot.Hand.FirstOrDefault(c => c.Type == BangCardType.Saloon);
                    if (saloon is not null) return engine.PlayCard(state, bot.PlayerId, saloon.Id);
                }

                // 3. Equip blue support cards (Barrel, Mustang, Scope, Dynamite)
                var blueSupport = bot.Hand.FirstOrDefault(c =>
                    c.Type is BangCardType.Barrel or BangCardType.Mustang or BangCardType.Scope or BangCardType.Dynamite &&
                    !bot.Equipment.Any(e => e.Type == c.Type));
                if (blueSupport is not null)
                {
                    return engine.PlayCard(state, bot.PlayerId, blueSupport.Id);
                }

                // 4. Equip a better weapon
                var currentRange = BangCatalog.GetWeaponRange(bot.Weapon?.Type);
                var betterWeapon = bot.Hand
                    .Where(c => BangCatalog.IsWeapon(c.Type))
                    .FirstOrDefault(w =>
                        BangCatalog.GetWeaponRange(w.Type) > currentRange ||
                        (w.Type == BangCardType.Volcanic &&
                         bot.Weapon?.Type != BangCardType.Volcanic &&
                         bot.Hand.Count(c => c.Type == BangCardType.Bang) >= 2));
                if (betterWeapon is not null)
                {
                    return engine.PlayCard(state, bot.PlayerId, betterWeapon.Id);
                }

                // 5. Play Jail on a non-Sheriff enemy
                var jail = bot.Hand.FirstOrDefault(c => c.Type == BangCardType.Jail);
                if (jail is not null)
                {
                    var jailTarget = PickPreferredEnemies(state, bot)
                        .FirstOrDefault(p => p.Role != BangRole.Sheriff && !p.Equipment.Any(e => e.Type == BangCardType.Jail));
                    if (jailTarget is not null)
                    {
                        return engine.PlayCard(state, bot.PlayerId, jail.Id, jailTarget.PlayerId);
                    }
                }

                // 6. Panic! (range 1) & Cat Balou
                var panic = bot.Hand.FirstOrDefault(c => c.Type == BangCardType.Panic);
                if (panic is not null)
                {
                    var target = PickPreferredEnemies(state, bot)
                        .FirstOrDefault(p =>
                            BangEngine.CalculateDistance(state, bot.PlayerId, p.PlayerId) <= 1 &&
                            (p.Hand.Count > 0 || p.Weapon is not null || p.Equipment.Count > 0));
                    if (target is not null)
                    {
                        var eqId = target.Hand.Count == 0
                            ? (target.Equipment.FirstOrDefault()?.Id ?? target.Weapon?.Id)
                            : null;
                        return engine.PlayCard(state, bot.PlayerId, panic.Id, target.PlayerId, eqId);
                    }
                }

                var catBalou = bot.Hand.FirstOrDefault(c => c.Type == BangCardType.CatBalou);
                if (catBalou is not null)
                {
                    var target = PickPreferredEnemies(state, bot)
                        .FirstOrDefault(p => p.Hand.Count > 0 || p.Weapon is not null || p.Equipment.Count > 0);
                    if (target is not null)
                    {
                        var eqId = target.Equipment.FirstOrDefault()?.Id ??
                                   (target.Hand.Count == 0 ? target.Weapon?.Id : null);
                        return engine.PlayCard(state, bot.PlayerId, catBalou.Id, target.PlayerId, eqId);
                    }
                }

                // 7. Area attacks (Gatling / Indians!)
                var aoe = bot.Hand.FirstOrDefault(c => c.Type is BangCardType.Gatling or BangCardType.Indians);
                if (aoe is not null)
                {
                    return engine.PlayCard(state, bot.PlayerId, aoe.Id);
                }

                // 8. Play BANG! if allowed and enemy in range
                var unlimited = bot.Character == BangCharacterId.WillyTheKid ||
                                bot.Weapon?.Type == BangCardType.Volcanic;
                if (unlimited || state.BangsPlayedThisTurn == 0)
                {
                    var bangCard = bot.Hand.FirstOrDefault(c =>
                        c.Type == BangCardType.Bang ||
                        (bot.Character == BangCharacterId.CalamityJanet && c.Type == BangCardType.Missed && bot.Hand.Count(x => x.Type == BangCardType.Missed) > 1));
                    if (bangCard is not null)
                    {
                        var range = BangCatalog.GetWeaponRange(bot.Weapon?.Type);
                        var target = PickPreferredEnemies(state, bot)
                            .FirstOrDefault(p => BangEngine.CalculateDistance(state, bot.PlayerId, p.PlayerId) <= range);
                        if (target is not null)
                        {
                            return engine.PlayCard(state, bot.PlayerId, bangCard.Id, target.PlayerId);
                        }
                    }
                }

                // 9. Play Duel if holding at least 1 BANG!
                var duel = bot.Hand.FirstOrDefault(c => c.Type == BangCardType.Duel);
                if (duel is not null && bot.Hand.Any(c => c.Type == BangCardType.Bang))
                {
                    var target = PickPreferredEnemies(state, bot).FirstOrDefault();
                    if (target is not null)
                    {
                        return engine.PlayCard(state, bot.PlayerId, duel.Id, target.PlayerId);
                    }
                }

                return engine.EndTurn(state, bot.PlayerId);
            }

            default:
                return null;
        }
    }

    private static List<BangPlayerState> PickPreferredEnemies(BangGameState state, BangPlayerState bot)
    {
        var others = state.Players.Where(p => p.IsAlive && p.PlayerId != bot.PlayerId).ToList();
        return bot.Role switch
        {
            // Outlaws prioritize shooting the Sheriff!
            BangRole.Outlaw => others.OrderByDescending(p => p.Role == BangRole.Sheriff).ThenBy(p => p.Hp).ToList(),
            // Deputy avoids shooting the Sheriff
            BangRole.Deputy => others.OrderBy(p => p.Role == BangRole.Sheriff).ThenBy(p => p.Hp).ToList(),
            // Renegade avoids killing Sheriff until last 1v1
            BangRole.Renegade when others.Count > 1 => others.OrderBy(p => p.Role == BangRole.Sheriff).ThenBy(p => p.Hp).ToList(),
            _ => others.OrderBy(p => p.Hp).ToList()
        };
    }

    private static int CardPriority(BangCard card) => card.Type switch
    {
        BangCardType.Barrel => 95,
        BangCardType.WellsFargo => 90,
        BangCardType.Stagecoach => 85,
        BangCardType.Volcanic => 82,
        BangCardType.Winchester => 80,
        BangCardType.Remington => 76,
        BangCardType.Schofield => 72,
        BangCardType.Mustang => 70,
        BangCardType.Scope => 68,
        BangCardType.Beer => 65,
        BangCardType.Bang => 60,
        BangCardType.Missed => 58,
        BangCardType.Gatling => 56,
        BangCardType.Indians => 54,
        BangCardType.Panic => 52,
        BangCardType.CatBalou => 50,
        BangCardType.Jail => 48,
        BangCardType.Duel => 44,
        BangCardType.GeneralStore => 42,
        BangCardType.Saloon => 40,
        _ => 20
    };
}
