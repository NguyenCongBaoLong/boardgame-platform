using BoardGame.Engine;
using Xunit;

namespace BoardGame.Engine.Tests;

public class SkullEngineTests
{
    private static SkullRoomState CreateStartedRoom(int playerCount = 3, int seed = 10)
    {
        var state = SkullEngine.CreateRoom("SKL01", "p1", "Alice");
        for (var i = 2; i <= playerCount; i++)
            Assert.True(SkullEngine.AddPlayer(state, $"p{i}", $"Player{i}").IsOk);
        Assert.True(SkullEngine.StartGame(state, "p1", new Random(seed)).IsOk);
        state.CurrentPlayerIndex = 0; // Deterministic starter for tests
        return state;
    }

    [Fact]
    public void AntiCheat_HidesOtherPlayersFaceDownDiscs_AndEnforcesFlipOwnStackFirst()
    {
        var state = CreateStartedRoom(3);
        Assert.Equal(SkullPhase.InitialPlacement, state.Phase);

        Assert.True(SkullEngine.PlaceDisc(state, "p1", SkullDiscType.Flower).IsOk);
        Assert.True(SkullEngine.PlaceDisc(state, "p2", SkullDiscType.Skull).IsOk);
        Assert.True(SkullEngine.PlaceDisc(state, "p3", SkullDiscType.Flower).IsOk);
        Assert.Equal(SkullPhase.PlacingOrBidding, state.Phase);

        // Anti-cheat: p1 sees own disc, does NOT see p2's or p3's face-down disc
        var p1View = SkullEngine.ToPlayerView(state, "p1");
        Assert.Equal(SkullDiscType.Flower, p1View.Players[0].Stack[0].Type);
        Assert.Null(p1View.Players[1].Stack[0].Type);
        Assert.Null(p1View.Players[2].Stack[0].Type);

        // p1 bids 2 -> p2 passes -> p3 passes -> p1 enters Revealing
        Assert.True(SkullEngine.PlaceBid(state, "p1", 2).IsOk);
        Assert.True(SkullEngine.PassBid(state, "p2").IsOk);
        Assert.True(SkullEngine.PassBid(state, "p3").IsOk);
        Assert.Equal(SkullPhase.Revealing, state.Phase);

        // p1 MUST flip own stack first -> attempting p3 first must fail!
        Assert.False(SkullEngine.RevealTopDisc(state, "p1", "p3").IsOk);

        // Flip own flower, then p3's flower -> challenge succeeds (+1 point)!
        Assert.True(SkullEngine.RevealTopDisc(state, "p1", "p1").IsOk);
        Assert.True(SkullEngine.RevealTopDisc(state, "p1", "p3").IsOk);

        Assert.Equal(1, state.Players[0].Points);
        Assert.Equal(SkullPhase.RoundResult, state.Phase);
        Assert.True(state.LastChallengeSucceeded);
    }

    [Fact]
    public void HittingOwnSkull_LetsChallengerChooseDiscToLose()
    {
        var state = CreateStartedRoom(3);
        Assert.True(SkullEngine.PlaceDisc(state, "p1", SkullDiscType.Skull).IsOk);
        Assert.True(SkullEngine.PlaceDisc(state, "p2", SkullDiscType.Flower).IsOk);
        Assert.True(SkullEngine.PlaceDisc(state, "p3", SkullDiscType.Flower).IsOk);

        // p1 bluffs bid 3 (max) -> immediately enters Revealing
        Assert.True(SkullEngine.PlaceBid(state, "p1", 3).IsOk);
        Assert.Equal(SkullPhase.Revealing, state.Phase);

        // p1 flips own Skull -> enters ChooseDiscToLose
        Assert.True(SkullEngine.RevealTopDisc(state, "p1", "p1").IsOk);
        Assert.Equal(SkullPhase.ChooseDiscToLose, state.Phase);

        Assert.True(SkullEngine.ChooseDiscToLose(state, "p1", SkullDiscType.Flower).IsOk);
        Assert.Equal(3, state.Players[0].TotalDiscs.Count);
        Assert.Equal(SkullPhase.RoundResult, state.Phase);
    }

    [Fact]
    public void TwoPoints_WinsGameImmediately()
    {
        var state = CreateStartedRoom(3);
        state.Players[0].Points = 1;

        Assert.True(SkullEngine.PlaceDisc(state, "p1", SkullDiscType.Flower).IsOk);
        Assert.True(SkullEngine.PlaceDisc(state, "p2", SkullDiscType.Flower).IsOk);
        Assert.True(SkullEngine.PlaceDisc(state, "p3", SkullDiscType.Flower).IsOk);

        Assert.True(SkullEngine.PlaceBid(state, "p1", 1).IsOk);
        Assert.True(SkullEngine.PassBid(state, "p2").IsOk);
        Assert.True(SkullEngine.PassBid(state, "p3").IsOk);

        Assert.True(SkullEngine.RevealTopDisc(state, "p1", "p1").IsOk);
        Assert.Equal(SkullPhase.GameOver, state.Phase);
        Assert.Equal("p1", state.WinnerPlayerId);
    }

    [Fact]
    public void FullBotGame_CompletesCleanly()
    {
        var state = SkullEngine.CreateRoom("SKLBOT", "host", "Host");
        Assert.True(SkullEngine.AddBot(state, "host").IsOk);
        Assert.True(SkullEngine.AddBot(state, "host").IsOk);
        Assert.True(SkullEngine.AddBot(state, "host").IsOk);
        state.Players[0].IsBot = true;

        Assert.True(SkullEngine.StartGame(state, "host", new Random(77)).IsOk);

        var rng = new Random(88);
        var safety = 0;
        while (state.Phase != SkullPhase.GameOver && safety++ < 800)
        {
            Assert.True(SkullEngine.StepOneBotAction(state, rng));
        }

        Assert.Equal(SkullPhase.GameOver, state.Phase);
        Assert.NotNull(state.WinnerPlayerId);
    }
}
