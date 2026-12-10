using BoardGame.Engine;
using BoardGame.Engine.Nana;
using Xunit;

namespace BoardGame.Engine.Tests;

public class NanaEngineTests
{
    private sealed class FixedRandomProvider(int value = 0) : IRandomProvider
    {
        public int Next(int maxValue) => maxValue <= 0 ? 0 : value % maxValue;
    }

    private static (NanaEngine Engine, NanaGameState State) CreateStartedGame(int playerCount = 4)
    {
        var engine = new NanaEngine(new FixedRandomProvider(0));
        var state = engine.CreateRoom("NANA01", "p1", "Alice", "t1");
        for (var i = 2; i <= playerCount; i++)
        {
            Assert.True(engine.JoinRoom(state, $"p{i}", $"P{i}", $"t{i}").Success);
        }
        Assert.True(engine.StartGame(state, "p1").Success);
        return (engine, state);
    }

    [Fact]
    public void StartGame_DealsSortedHandsAnd36TotalCards()
    {
        var (_, state) = CreateStartedGame(4);

        Assert.Equal(NanaPhase.Playing, state.Phase);
        Assert.All(state.Players, p =>
        {
            Assert.Equal(7, p.Hand.Count);
            // Must be strictly sorted ascending!
            for (var i = 1; i < p.Hand.Count; i++)
            {
                Assert.True(p.Hand[i - 1].Number <= p.Hand[i].Number);
            }
        });
        Assert.Equal(8, state.CenterSlots.Count);
        Assert.Equal(36, state.Players.Sum(p => p.Hand.Count) + state.CenterSlots.Count(s => s.Card is not null));
    }

    [Fact]
    public void CollectingSevenTrio_WinsImmediately()
    {
        var (engine, state) = CreateStartedGame(3);
        state.Players[0].Hand = [new("a", 7), new("b", 7)];
        state.CenterSlots[0].Card = new("c", 7);

        Assert.True(engine.RevealPlayerExtreme(state, "p1", "p1", highest: false).Success);
        Assert.True(engine.RevealPlayerExtreme(state, "p1", "p1", highest: false).Success);
        Assert.True(engine.RevealCenter(state, "p1", 0).Success);

        Assert.Equal(NanaPhase.GameOver, state.Phase);
        Assert.Equal("p1", state.WinnerPlayerId);
        Assert.Contains(7, state.Players[0].CollectedTrios);
    }

    [Fact]
    public void TwoTriosSummingOrDifferingBySeven_WinsGame()
    {
        Assert.NotNull(NanaEngine.CheckWinCondition([2, 5]));   // 2 + 5 = 7
        Assert.NotNull(NanaEngine.CheckWinCondition([11, 4]));  // 11 - 4 = 7
        Assert.Null(NanaEngine.CheckWinCondition([2, 4]));      // neither 7 nor 3 trios
        Assert.NotNull(NanaEngine.CheckWinCondition([1, 2, 3])); // 3 trios wins
    }

    [Fact]
    public void MismatchEntersPauseThenAdvancesTurn()
    {
        var (engine, state) = CreateStartedGame(3);
        state.CenterSlots[0].Card = new("m1", 3);
        state.CenterSlots[1].Card = new("m2", 9);

        Assert.True(engine.RevealCenter(state, "p1", 0).Success);
        var res = engine.RevealCenter(state, "p1", 1);
        Assert.True(res.Success);
        Assert.True(res.StartOrResetReactionTimer);
        Assert.Equal(NanaPhase.MismatchPause, state.Phase);

        Assert.True(engine.ResolveMismatchPause(state).Success);
        Assert.Equal(NanaPhase.Playing, state.Phase);
        Assert.Empty(state.RevealedThisTurn);
        Assert.Equal(1, state.CurrentTurnPlayerIndex);
    }

    [Fact]
    public void AddBot_And_NanaBot_ExecutesTurnCleanly()
    {
        var rng = new FixedRandomProvider(0);
        var engine = new NanaEngine(rng);
        var state = engine.CreateRoom("NABOT1", "p1", "Host", "t1");
        Assert.True(engine.AddBot(state, "p1").Success);
        Assert.True(engine.AddBot(state, "p1").Success);
        Assert.True(engine.StartGame(state, "p1").Success);

        state.CurrentTurnPlayerIndex = 1; // Bot's turn
        Assert.True(NanaBot.NeedsBotAction(state));
        var r = NanaBot.ExecuteOneBotStep(engine, state, rng);
        Assert.NotNull(r);
        Assert.True(r!.Success, r.Error);
    }
}
