using BoardGame.Engine.Models;

namespace BoardGame.Engine.Uno;

public static class UnoBot
{
    public static bool NeedsBotAction(UnoGameState state)
    {
        return state.Phase == UnoPhase.Playing &&
               state.Players.Count > 0 &&
               state.CurrentTurnPlayerIndex >= 0 &&
               state.CurrentTurnPlayerIndex < state.Players.Count &&
               state.Players[state.CurrentTurnPlayerIndex].IsBot;
    }

    public static EngineResult? ExecuteOneBotStep(UnoEngine engine, UnoGameState state)
    {
        if (!NeedsBotAction(state)) return null;

        var bot = state.Players[state.CurrentTurnPlayerIndex];
        var playable = bot.Hand.Where(c => UnoEngine.CanPlayCard(state, c)).ToList();

        if (playable.Count > 0)
        {
            // Call UNO right before playing down to 1 card
            if (bot.Hand.Count == 2 && !bot.HasCalledUno)
            {
                engine.CallUno(state, bot.PlayerId);
            }

            // Prefer colored cards first, save Wilds for last
            var chosen = playable
                .OrderByDescending(c => c.Color != UnoColor.Wild ? 1 : 0)
                .ThenByDescending(c => c.Value is UnoCardValue.DrawTwo or UnoCardValue.Skip or UnoCardValue.Reverse ? 1 : 0)
                .First();

            UnoColor? wildColor = null;
            if (chosen.Color == UnoColor.Wild)
            {
                wildColor = PickMostAbundantColor(bot.Hand, chosen.Id);
            }

            return engine.PlayCard(state, bot.PlayerId, chosen.Id, wildColor);
        }

        if (state.HasDrawnThisTurn)
        {
            return engine.PassTurn(state, bot.PlayerId);
        }

        return engine.DrawCard(state, bot.PlayerId);
    }

    private static UnoColor PickMostAbundantColor(List<UnoCard> hand, string excludeCardId)
    {
        var counts = new Dictionary<UnoColor, int>
        {
            [UnoColor.Red] = 0,
            [UnoColor.Yellow] = 0,
            [UnoColor.Green] = 0,
            [UnoColor.Blue] = 0
        };

        foreach (var c in hand)
        {
            if (c.Id != excludeCardId && c.Color != UnoColor.Wild)
            {
                counts[c.Color]++;
            }
        }

        return counts.OrderByDescending(kv => kv.Value).First().Key;
    }
}
