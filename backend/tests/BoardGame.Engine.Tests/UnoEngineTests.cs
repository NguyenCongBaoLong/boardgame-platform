using BoardGame.Engine;
using BoardGame.Engine.Uno;
using Xunit;

namespace BoardGame.Engine.Tests;

public class UnoEngineTests
{
    private sealed class FixedRandomProvider(int value = 0) : IRandomProvider
    {
        public int Next(int maxValue) => maxValue <= 0 ? 0 : value % maxValue;
    }

    private static (UnoEngine Engine, UnoGameState State) CreateStartedGame(int playerCount = 3)
    {
        var engine = new UnoEngine(new FixedRandomProvider(0));
        var state = engine.CreateRoom("UNO001", "p1", "Alice", "t1");
        for (var i = 2; i <= playerCount; i++)
        {
            Assert.True(engine.JoinRoom(state, $"p{i}", $"P{i}", $"t{i}").Success);
        }
        Assert.True(engine.StartGame(state, "p1").Success);
        return (engine, state);
    }

    [Fact]
    public void StartGame_DealsSevenCardsAndBuilds108CardDeck()
    {
        var (_, state) = CreateStartedGame(3);

        Assert.Equal(UnoPhase.Playing, state.Phase);
        Assert.All(state.Players, p => Assert.Equal(7, p.Hand.Count));
        // 3 * 7 dealt + 1 starter + remaining draw pile = 108
        Assert.Equal(108, state.Players.Sum(p => p.Hand.Count) + state.DiscardPile.Count + state.DrawPile.Count);
    }

    [Fact]
    public void Reverse_FlipsDirectionWithThreePlayers_AndActsAsSkipWithTwoPlayers()
    {
        var (engine, state3) = CreateStartedGame(3);
        var rev3 = new UnoCard("rev-3", state3.ActiveColor, UnoCardValue.Reverse);
        state3.Players[0].Hand.Add(rev3);

        Assert.True(engine.PlayCard(state3, "p1", rev3.Id).Success);
        Assert.Equal(-1, state3.Direction);
        Assert.Equal(2, state3.CurrentTurnPlayerIndex); // wrapped backwards to p3

        var (engine2, state2) = CreateStartedGame(2);
        var rev2 = new UnoCard("rev-2", state2.ActiveColor, UnoCardValue.Reverse);
        state2.Players[0].Hand.Add(rev2);

        Assert.True(engine2.PlayCard(state2, "p1", rev2.Id).Success);
        Assert.Equal(0, state2.CurrentTurnPlayerIndex); // acts like Skip -> still Alice's turn!
    }

    [Fact]
    public void DrawTwo_StacksAndForcesPenaltyDraw()
    {
        var (engine, state) = CreateStartedGame(3);
        var dt1 = new UnoCard("dt-1", state.ActiveColor, UnoCardValue.DrawTwo);
        var dt2 = new UnoCard("dt-2", UnoColor.Blue, UnoCardValue.DrawTwo);
        state.Players[0].Hand.Add(dt1);
        state.Players[1].Hand.Add(dt2);

        Assert.True(engine.PlayCard(state, "p1", dt1.Id).Success);
        Assert.Equal(2, state.PendingDrawCount);
        Assert.Equal(1, state.CurrentTurnPlayerIndex);

        // Bob stacks another +2 -> total +4 for P3!
        Assert.True(engine.PlayCard(state, "p2", dt2.Id).Success);
        Assert.Equal(4, state.PendingDrawCount);
        Assert.Equal(2, state.CurrentTurnPlayerIndex);

        var p3Before = state.Players[2].Hand.Count;
        Assert.True(engine.DrawCard(state, "p3").Success);
        Assert.Equal(p3Before + 4, state.Players[2].Hand.Count);
        Assert.Equal(0, state.PendingDrawCount);
        Assert.Equal(0, state.CurrentTurnPlayerIndex);
    }

    [Fact]
    public void WildDrawFour_ChangesColorAndForcesNextPlayerToDrawFourAndSkip()
    {
        var (engine, state) = CreateStartedGame(3);
        var w4 = new UnoCard("w4-1", UnoColor.Wild, UnoCardValue.WildDrawFour);
        state.Players[0].Hand.Add(w4);

        var p2Before = state.Players[1].Hand.Count;
        Assert.False(engine.PlayCard(state, "p1", w4.Id, null).Success); // must pick a color
        Assert.True(engine.PlayCard(state, "p1", w4.Id, UnoColor.Green).Success);

        Assert.Equal(UnoColor.Green, state.ActiveColor);
        Assert.Equal(4, state.PendingDrawCount);
        Assert.Equal(1, state.CurrentTurnPlayerIndex); // P2 can stack +4 or draw 4

        // P2 cannot stack +2 on top of +4
        var d2On4 = new UnoCard("d2-on-4", UnoColor.Green, UnoCardValue.DrawTwo);
        state.Players[1].Hand.Add(d2On4);
        Assert.False(engine.PlayCard(state, "p2", d2On4.Id).Success);

        Assert.True(engine.DrawCard(state, "p2").Success);
        Assert.Equal(p2Before + 5, state.Players[1].Hand.Count); // +1 added d2On4 + 4 drawn
        Assert.Equal(0, state.PendingDrawCount);
        Assert.Equal(2, state.CurrentTurnPlayerIndex); // P2 drew 4 & skipped -> P3's turn

        // Now verify +4 CAN stack on top of +2 (+2 + +4 = +6)!
        var p3d2 = new UnoCard("p3-d2", state.ActiveColor, UnoCardValue.DrawTwo);
        var p1w4 = new UnoCard("p1-w4", UnoColor.Wild, UnoCardValue.WildDrawFour);
        state.Players[2].Hand.Add(p3d2);
        state.Players[0].Hand.Add(p1w4);
        Assert.True(engine.PlayCard(state, "p3", p3d2.Id).Success);
        Assert.Equal(2, state.PendingDrawCount);
        Assert.True(engine.PlayCard(state, "p1", p1w4.Id, UnoColor.Blue).Success);
        Assert.Equal(6, state.PendingDrawCount);
        Assert.Equal(UnoColor.Blue, state.ActiveColor);
    }

    [Fact]
    public void CatchUno_PenalizesPlayerWhoForgotToCallUno_AndZeroCardsWins()
    {
        var (engine, state) = CreateStartedGame(2);
        state.Players[0].Hand.Clear();
        var c1 = new UnoCard("win-1", state.ActiveColor, UnoCardValue.Five);
        var c2 = new UnoCard("win-2", state.ActiveColor, UnoCardValue.Six);
        state.Players[0].Hand.AddRange([c1, c2]);

        // Alice plays down to 1 card WITHOUT calling UNO!
        Assert.True(engine.PlayCard(state, "p1", c1.Id).Success);
        Assert.Single(state.Players[0].Hand);
        Assert.False(state.Players[0].HasCalledUno);

        // Bob catches Alice -> Alice draws +2 penalty!
        Assert.True(engine.CatchUno(state, "p2", "p1").Success);
        Assert.Equal(3, state.Players[0].Hand.Count);

        // Reset Alice to 1 playable card, call UNO, and win!
        state.CurrentTurnPlayerIndex = 0;
        state.Players[0].Hand.Clear();
        state.Players[0].Hand.Add(c2);
        Assert.True(engine.CallUno(state, "p1").Success);
        Assert.True(engine.PlayCard(state, "p1", c2.Id).Success);

        Assert.Equal(UnoPhase.GameOver, state.Phase);
        Assert.Equal("p1", state.WinnerPlayerId);
    }

    [Fact]
    public void AddBot_And_UnoBot_RunsBotTurnsCleanly()
    {
        var engine = new UnoEngine(new FixedRandomProvider(0));
        var state = engine.CreateRoom("UBOT01", "p1", "Host", "t1");
        Assert.True(engine.AddBot(state, "p1").Success);
        Assert.True(engine.StartGame(state, "p1").Success);

        state.CurrentTurnPlayerIndex = 1; // Bot's turn
        Assert.True(UnoBot.NeedsBotAction(state));
        var res = UnoBot.ExecuteOneBotStep(engine, state);
        Assert.NotNull(res);
        Assert.True(res!.Success, res.Error);
    }
}
