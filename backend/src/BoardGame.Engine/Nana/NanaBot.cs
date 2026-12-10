using BoardGame.Engine.Models;

namespace BoardGame.Engine.Nana;

public static class NanaBot
{
    public static bool NeedsBotAction(NanaGameState state)
    {
        return state.Phase == NanaPhase.Playing &&
               state.Players.Count > 0 &&
               state.CurrentTurnPlayerIndex >= 0 &&
               state.CurrentTurnPlayerIndex < state.Players.Count &&
               state.Players[state.CurrentTurnPlayerIndex].IsBot;
    }

    public static EngineResult? ExecuteOneBotStep(
        NanaEngine engine,
        NanaGameState state,
        IRandomProvider random)
    {
        if (!NeedsBotAction(state)) return null;

        var bot = state.Players[state.CurrentTurnPlayerIndex];
        var revealedIds = state.RevealedThisTurn.Select(r => r.Card.Id).ToHashSet();
        var botUnrevealed = bot.Hand.Where(c => !revealedIds.Contains(c.Id)).ToList();

        // If 1 or 2 cards already revealed, check if bot's own min/max matches!
        if (state.RevealedThisTurn.Count > 0)
        {
            var targetNum = state.RevealedThisTurn[0].Card.Number;
            if (botUnrevealed.Count > 0)
            {
                if (botUnrevealed[0].Number == targetNum)
                {
                    return engine.RevealPlayerExtreme(state, bot.PlayerId, bot.PlayerId, highest: false);
                }
                if (botUnrevealed[^1].Number == targetNum)
                {
                    return engine.RevealPlayerExtreme(state, bot.PlayerId, bot.PlayerId, highest: true);
                }
            }
        }
        else if (botUnrevealed.Count >= 2)
        {
            // Start with a pair on bot's own min or max edge if available!
            if (botUnrevealed[0].Number == botUnrevealed[1].Number)
            {
                return engine.RevealPlayerExtreme(state, bot.PlayerId, bot.PlayerId, highest: false);
            }
            if (botUnrevealed[^1].Number == botUnrevealed[^2].Number)
            {
                return engine.RevealPlayerExtreme(state, bot.PlayerId, bot.PlayerId, highest: true);
            }
        }

        // Otherwise pick either an unrevealed center slot or an opponent's min/max
        var availableCenter = state.CenterSlots
            .Where(s => s.Card is not null &&
                        !state.RevealedThisTurn.Any(r => r.SourceType == "Center" && r.CenterSlotIndex == s.SlotIndex))
            .ToList();

        var availablePlayers = state.Players
            .Where(p => p.Hand.Any(c => !revealedIds.Contains(c.Id)))
            .ToList();

        if (availableCenter.Count > 0 && (availablePlayers.Count == 0 || random.Next(100) < 45))
        {
            var slot = availableCenter[random.Next(availableCenter.Count)];
            return engine.RevealCenter(state, bot.PlayerId, slot.SlotIndex);
        }

        if (availablePlayers.Count > 0)
        {
            var target = availablePlayers[random.Next(availablePlayers.Count)];
            var askHighest = state.RevealedThisTurn.Count > 0
                ? state.RevealedThisTurn[0].Card.Number >= 7
                : random.Next(2) == 1;
            return engine.RevealPlayerExtreme(state, bot.PlayerId, target.PlayerId, highest: askHighest);
        }

        return null;
    }
}
