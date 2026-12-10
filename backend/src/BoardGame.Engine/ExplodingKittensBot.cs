using BoardGame.Engine.Cards;
using BoardGame.Engine.Models;

namespace BoardGame.Engine;

public static class ExplodingKittensBot
{
    public static bool NeedsBotAction(GameState state)
    {
        return state.Phase switch
        {
            GamePhase.ReactionWindowNope => state.PendingAction is { } pa &&
                state.Players.Any(p =>
                    p.IsAlive &&
                    p.IsBot &&
                    p.PlayerId != pa.LastReactionActorPlayerId &&
                    !pa.PassedNopePlayerIds.Contains(p.PlayerId)),

            GamePhase.TurnActionWindow =>
                state.Players.Count > 0 &&
                state.CurrentTurnPlayerIndex >= 0 &&
                state.CurrentTurnPlayerIndex < state.Players.Count &&
                state.Players[state.CurrentTurnPlayerIndex] is { IsAlive: true, IsBot: true },

            GamePhase.PendingChoiceDefuse =>
                state.DefusingPlayerId is not null &&
                state.Players.Any(p => p.PlayerId == state.DefusingPlayerId && p.IsBot),

            GamePhase.PendingChoiceTarget => state.PendingAction is { } pa &&
                ((pa.IsWaitingForFavorCard &&
                  state.Players.Any(p => p.PlayerId == pa.TargetPlayerId && p.IsBot)) ||
                 (!pa.IsWaitingForFavorCard &&
                  state.Players.Any(p => p.PlayerId == pa.ActorPlayerId && p.IsBot))),

            _ => false
        };
    }

    public static EngineResult? ExecuteOneBotStep(
        ExplodingKittensEngine engine,
        GameState state,
        IRandomProvider random)
    {
        switch (state.Phase)
        {
            case GamePhase.ReactionWindowNope when state.PendingAction is { } pa:
            {
                var bot = state.Players.FirstOrDefault(p =>
                    p.IsAlive &&
                    p.IsBot &&
                    p.PlayerId != pa.LastReactionActorPlayerId &&
                    !pa.PassedNopePlayerIds.Contains(p.PlayerId));
                if (bot is null) return null;

                var nopeCard = bot.Hand.FirstOrDefault(c => c.Type == CardType.Nope);
                var threatening = pa.Kind is PendingActionKind.Attack or PendingActionKind.Favor
                    or PendingActionKind.TwoOfAKindSteal or PendingActionKind.ThreeOfAKindDemand;

                if (nopeCard is not null && threatening && pa.NopeCount == 0 && random.Next(100) < 40)
                {
                    return engine.PlayNope(state, bot.PlayerId, nopeCard.Id);
                }

                return engine.PassNope(state, bot.PlayerId);
            }

            case GamePhase.PendingChoiceDefuse when state.DefusingPlayerId is not null:
            {
                var bot = state.Players.FirstOrDefault(p => p.PlayerId == state.DefusingPlayerId && p.IsBot);
                if (bot is null) return null;

                var insertIdx = state.DrawPile.Count == 0 ? 0 : random.Next(state.DrawPile.Count + 1);
                return engine.ReinsertExplodingKitten(state, bot.PlayerId, insertIdx);
            }

            case GamePhase.PendingChoiceTarget when state.PendingAction is { } pa:
            {
                if (pa.IsWaitingForFavorCard)
                {
                    var targetBot = state.Players.FirstOrDefault(p => p.PlayerId == pa.TargetPlayerId && p.IsBot);
                    if (targetBot is null || targetBot.Hand.Count == 0) return null;
                    var leastValuable = targetBot.Hand.OrderBy(CardValue).First();
                    return engine.GiveFavorCard(state, targetBot.PlayerId, leastValuable.Id);
                }

                var actorBot = state.Players.FirstOrDefault(p => p.PlayerId == pa.ActorPlayerId && p.IsBot);
                if (actorBot is null) return null;

                if (pa.IsWaitingForDiscardPick)
                {
                    var eligible = ExplodingKittensEngine.GetEligibleDiscardCards(state, pa);
                    if (eligible.Count == 0) return null;
                    var best = eligible.OrderByDescending(CardValue).First();
                    return engine.PickDiscardCard(state, actorBot.PlayerId, best.Id);
                }

                var bestTarget = state.Players
                    .Where(p => p.IsAlive && p.PlayerId != actorBot.PlayerId)
                    .OrderByDescending(p => p.Hand.Count)
                    .FirstOrDefault();
                if (bestTarget is null) return null;

                if (pa.IsWaitingForThreeOfAKindChoice)
                {
                    return engine.ResolveThreeOfAKind(state, actorBot.PlayerId, bestTarget.PlayerId, CardType.Defuse);
                }

                if (pa.IsWaitingForTargetSelection)
                {
                    return engine.SelectTarget(state, actorBot.PlayerId, bestTarget.PlayerId);
                }

                return null;
            }

            case GamePhase.TurnActionWindow:
            {
                var bot = state.Players[state.CurrentTurnPlayerIndex];
                if (!bot.IsAlive || !bot.IsBot) return null;

                var topIsBomb = state.PeekPlayerId == bot.PlayerId &&
                                state.PeekCards.Count > 0 &&
                                state.PeekCards[0].Type == CardType.ExplodingKitten;

                if (topIsBomb)
                {
                    var escape = bot.Hand.FirstOrDefault(c =>
                        c.Type is CardType.Attack or CardType.Skip or CardType.Shuffle);
                    if (escape is not null)
                    {
                        return engine.PlayCards(state, bot.PlayerId, [escape.Id]);
                    }
                }

                // Occasionally play a strategic card before drawing
                if (state.PeekPlayerId != bot.PlayerId && random.Next(100) < 45)
                {
                    var stf = bot.Hand.FirstOrDefault(c => c.Type == CardType.SeeTheFuture);
                    if (stf is not null)
                    {
                        return engine.PlayCards(state, bot.PlayerId, [stf.Id]);
                    }

                    // Try 2-of-a-kind Cat steal if opponent has cards
                    var oppWithCards = state.Players.FirstOrDefault(p =>
                        p.IsAlive && p.PlayerId != bot.PlayerId && p.Hand.Count > 0);
                    if (oppWithCards is not null)
                    {
                        var catPair = bot.Hand
                            .Where(c => CardCatalog.IsCatCard(c.Type))
                            .GroupBy(c => c.Type)
                            .FirstOrDefault(g => g.Count() >= 2);
                        if (catPair is not null)
                        {
                            var ids = catPair.Take(2).Select(c => c.Id).ToList();
                            return engine.PlayCards(state, bot.PlayerId, ids, oppWithCards.PlayerId);
                        }

                        var favor = bot.Hand.FirstOrDefault(c => c.Type == CardType.Favor);
                        if (favor is not null)
                        {
                            return engine.PlayCards(state, bot.PlayerId, [favor.Id], oppWithCards.PlayerId);
                        }
                    }

                    var aggressive = bot.Hand.FirstOrDefault(c => c.Type is CardType.Attack or CardType.Skip);
                    if (aggressive is not null && random.Next(100) < 45)
                    {
                        return engine.PlayCards(state, bot.PlayerId, [aggressive.Id]);
                    }
                }

                return engine.DrawCard(state, bot.PlayerId);
            }

            default:
                return null;
        }
    }

    private static int CardValue(Card card) => card.Type switch
    {
        CardType.Defuse => 100,
        CardType.Nope => 80,
        CardType.Attack => 70,
        CardType.Skip => 65,
        CardType.SeeTheFuture => 55,
        CardType.Favor => 50,
        CardType.Shuffle => 45,
        _ => 10
    };
}
