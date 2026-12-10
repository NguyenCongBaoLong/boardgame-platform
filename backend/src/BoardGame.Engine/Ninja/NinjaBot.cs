using BoardGame.Engine.Models;

namespace BoardGame.Engine.Ninja;

public static class NinjaBot
{
    public static bool NeedsBotAction(NinjaGameState state)
    {
        return state.Phase switch
        {
            NinjaPhase.DraftStep1 or NinjaPhase.DraftStep2 =>
                state.Players.Any(p => p.IsBot && !p.HasSubmittedDraft && p.DraftPack.Count > 0),

            NinjaPhase.NightPhase =>
                state.ActiveNightPlayerId is not null &&
                state.Players.Any(p => p.PlayerId == state.ActiveNightPlayerId && p.IsBot && p.IsAlive),

            NinjaPhase.ShinobiDecision =>
                state.ShinobiPending is { } sp &&
                state.Players.Any(p => p.PlayerId == sp.ActorPlayerId && p.IsBot),

            _ => false
        };
    }

    public static EngineResult? ExecuteOneBotStep(
        NinjaEngine engine,
        NinjaGameState state,
        IRandomProvider random)
    {
        switch (state.Phase)
        {
            case NinjaPhase.DraftStep1:
            case NinjaPhase.DraftStep2:
            {
                var bot = state.Players.FirstOrDefault(p => p.IsBot && !p.HasSubmittedDraft && p.DraftPack.Count > 0);
                if (bot is null) return null;
                var best = bot.DraftPack.OrderByDescending(DraftPriority).First();
                return engine.SubmitDraftPick(state, bot.PlayerId, best.Id);
            }

            case NinjaPhase.ShinobiDecision when state.ShinobiPending is { } sp:
            {
                var bot = state.Players.FirstOrDefault(p => p.PlayerId == sp.ActorPlayerId && p.IsBot);
                if (bot is null) return null;

                // Kill if target is NOT on bot's House (Ronin kills anyone!)
                var shouldKill = bot.HouseCard.House == NinjaHouse.Ronin ||
                                 sp.TargetHouse.House != bot.HouseCard.House;
                return engine.ResolveShinobiDecision(state, bot.PlayerId, shouldKill);
            }

            case NinjaPhase.NightPhase when state.ActiveNightPlayerId is not null:
            {
                var bot = state.Players.FirstOrDefault(p => p.PlayerId == state.ActiveNightPlayerId && p.IsBot && p.IsAlive);
                if (bot is null) return null;

                var card = bot.Hand.FirstOrDefault(c => NinjaCatalog.GetNightStep(c.Type) == state.CurrentNightStep);
                if (card is null) return engine.PassNightStep(state, bot.PlayerId);

                var aliveOthers = state.Players.Where(p => p.IsAlive && p.PlayerId != bot.PlayerId).ToList();
                if (aliveOthers.Count == 0) return engine.PassNightStep(state, bot.PlayerId);

                if (card.Type == NinjaCardType.TricksterSwap)
                {
                    if (aliveOthers.Count < 2) return engine.PassNightStep(state, bot.PlayerId);
                    var t1 = aliveOthers[random.Next(aliveOthers.Count)];
                    var t2 = aliveOthers.First(p => p.PlayerId != t1.PlayerId);
                    return engine.PlayNightCard(state, bot.PlayerId, card.Id, t1.PlayerId, t2.PlayerId);
                }

                // Choose smart target using KnownIntel
                NinjaPlayerState target;
                if (card.Type is NinjaCardType.Spy or NinjaCardType.Mystic)
                {
                    var unknown = aliveOthers
                        .Where(p => !p.IsHousePubliclyRevealed && !bot.KnownIntel.Any(i => i.TargetPlayerId == p.PlayerId))
                        .ToList();
                    target = unknown.Count > 0 ? unknown[random.Next(unknown.Count)] : aliveOthers[random.Next(aliveOthers.Count)];
                }
                else if (card.Type == NinjaCardType.BlindAssassin)
                {
                    var knownEnemy = aliveOthers.FirstOrDefault(p =>
                    {
                        var intel = bot.KnownIntel.LastOrDefault(i => i.TargetPlayerId == p.PlayerId);
                        var house = p.IsHousePubliclyRevealed ? p.HouseCard.House : intel?.House;
                        return house is not null && (bot.HouseCard.House == NinjaHouse.Ronin || house != bot.HouseCard.House);
                    });

                    var safePool = aliveOthers.Where(p =>
                    {
                        var intel = bot.KnownIntel.LastOrDefault(i => i.TargetPlayerId == p.PlayerId);
                        var house = p.IsHousePubliclyRevealed ? p.HouseCard.House : intel?.House;
                        return house is null || house != bot.HouseCard.House;
                    }).ToList();

                    target = knownEnemy ?? (safePool.Count > 0 ? safePool[random.Next(safePool.Count)] : aliveOthers[random.Next(aliveOthers.Count)]);
                }
                else
                {
                    target = aliveOthers[random.Next(aliveOthers.Count)];
                }

                return engine.PlayNightCard(state, bot.PlayerId, card.Id, target.PlayerId);
            }

            default:
                return null;
        }
    }

    private static int DraftPriority(NinjaCard card) => card.Type switch
    {
        NinjaCardType.Shinobi => 95,
        NinjaCardType.Mastermind => 88,
        NinjaCardType.MirrorMonk => 82,
        NinjaCardType.Mystic => 76,
        NinjaCardType.Spy => 72,
        NinjaCardType.BlindAssassin => 68,
        NinjaCardType.Martyr => 60,
        NinjaCardType.TricksterReveal => 55,
        NinjaCardType.TricksterSwap => 50,
        _ => 10
    };
}
