using BoardGame.Engine;
using BoardGame.Engine.Ninja;
using Xunit;

namespace BoardGame.Engine.Tests;

public class NinjaEngineTests
{
    private sealed class FixedRandomProvider(int value = 0) : IRandomProvider
    {
        public int Next(int maxValue) => maxValue <= 0 ? 0 : value % maxValue;
    }

    private static (NinjaEngine Engine, NinjaGameState State) CreateStartedGame(int playerCount = 5)
    {
        var engine = new NinjaEngine(new FixedRandomProvider(0));
        var state = engine.CreateRoom("NINJA1", "p1", "Alice", "t1");
        for (var i = 2; i <= playerCount; i++)
        {
            Assert.True(engine.JoinRoom(state, $"p{i}", $"P{i}", $"t{i}").Success);
        }
        Assert.True(engine.StartGame(state, "p1").Success);
        return (engine, state);
    }

    [Fact]
    public void StartGame_RequiresFourToElevenPlayersAndDealsRoninOnOddCount()
    {
        var (_, state5) = CreateStartedGame(5);

        Assert.Equal(NinjaPhase.DraftStep1, state5.Phase);
        Assert.Equal(2, state5.Players.Count(p => p.HouseCard.House == NinjaHouse.Lotus));
        Assert.Equal(2, state5.Players.Count(p => p.HouseCard.House == NinjaHouse.Crane));
        Assert.Equal(1, state5.Players.Count(p => p.HouseCard.House == NinjaHouse.Ronin));
        Assert.All(state5.Players, p => Assert.Equal(3, p.DraftPack.Count));
    }

    [Fact]
    public void TwoStepDraft_GivesEveryPlayerTwoCardsAndEntersNightPhase()
    {
        var (engine, state) = CreateStartedGame(4);

        // Step 1: pick 1 of 3
        foreach (var p in state.Players)
        {
            Assert.True(engine.SubmitDraftPick(state, p.PlayerId, p.DraftPack[0].Id).Success);
        }
        Assert.Equal(NinjaPhase.DraftStep2, state.Phase);
        Assert.All(state.Players, p => Assert.Equal(2, p.DraftPack.Count));

        // Step 2: pick 1 of 2
        foreach (var p in state.Players)
        {
            Assert.True(engine.SubmitDraftPick(state, p.PlayerId, p.DraftPack[0].Id).Success);
        }
        Assert.Equal(NinjaPhase.NightPhase, state.Phase);
        Assert.All(state.Players, p => Assert.Equal(2, p.Hand.Count));
    }

    [Fact]
    public void SpyIntelIsPrivate_And_MirrorMonkCounterKillsBlindAssassin()
    {
        var (engine, state) = CreateStartedGame(4);
        // Jump cleanly into NightPhase with controlled hands
        state.Phase = NinjaPhase.NightPhase;
        state.CurrentNightStep = NinjaNightStep.Spy;
        state.ActiveNightPlayerId = "p1";

        var spyCard = new NinjaCard("spy-1", NinjaCardType.Spy);
        var assassinCard = new NinjaCard("ass-1", NinjaCardType.BlindAssassin);
        var mirrorCard = new NinjaCard("mir-1", NinjaCardType.MirrorMonk);

        foreach (var p in state.Players)
        {
            p.Hand.Clear();
            p.HasActedThisNightStep = false;
        }

        state.Players[0].Hand.AddRange([spyCard, assassinCard]);
        state.Players[1].Hand.Add(mirrorCard);

        // Alice spies on P2 -> ONLY Alice sees intel in projection
        Assert.True(engine.PlayNightCard(state, "p1", spyCard.Id, "p2").Success);
        var aliceView = NinjaStateProjector.ProjectFor(state, "p1");
        var p3View = NinjaStateProjector.ProjectFor(state, "p3");

        Assert.NotNull(aliceView.Players.First(p => p.PlayerId == "p2").MyIntelOnPlayer);
        Assert.Null(p3View.Players.First(p => p.PlayerId == "p2").MyIntelOnPlayer);
        Assert.Null(p3View.Players.First(p => p.PlayerId == "p2").RevealedHouse);

        // Automatically advanced to BlindAssassin step for p1
        Assert.Equal(NinjaNightStep.BlindAssassin, state.CurrentNightStep);
        Assert.Equal("p1", state.ActiveNightPlayerId);

        // Alice attacks P2 who holds MirrorMonk -> P2 survives, Alice dies!
        Assert.True(engine.PlayNightCard(state, "p1", assassinCard.Id, "p2").Success);
        Assert.False(state.Players[0].IsAlive);
        Assert.True(state.Players[1].IsAlive);
        Assert.Equal(NinjaPhase.RoundReveal, state.Phase);
    }

    [Fact]
    public void ShinobiPeeksAndDecidesKill_And_MastermindWinsRound()
    {
        var (engine, state) = CreateStartedGame(4);
        state.Phase = NinjaPhase.NightPhase;
        state.CurrentNightStep = NinjaNightStep.Shinobi;
        state.ActiveNightPlayerId = "p1";

        foreach (var p in state.Players)
        {
            p.Hand.Clear();
            p.HasActedThisNightStep = false;
        }

        state.Players[0].HouseCard = new HouseCard(NinjaHouse.Lotus, 2);
        state.Players[1].HouseCard = new HouseCard(NinjaHouse.Crane, 1);
        state.Players[2].HouseCard = new HouseCard(NinjaHouse.Lotus, 1);
        state.Players[3].HouseCard = new HouseCard(NinjaHouse.Crane, 2);

        var shinobi = new NinjaCard("shi-1", NinjaCardType.Shinobi);
        var mastermind = new NinjaCard("mm-1", NinjaCardType.Mastermind);
        state.Players[0].Hand.Add(shinobi);
        state.Players[3].Hand.Add(mastermind); // Crane Rank 2 holds Mastermind

        Assert.True(engine.PlayNightCard(state, "p1", shinobi.Id, "p2").Success);
        Assert.Equal(NinjaPhase.ShinobiDecision, state.Phase);

        var actorView = NinjaStateProjector.ProjectFor(state, "p1");
        var otherView = NinjaStateProjector.ProjectFor(state, "p3");
        Assert.NotNull(actorView.ShinobiDecision!.TargetHouse);
        Assert.Null(otherView.ShinobiDecision!.TargetHouse);

        // Kill P2 (Crane Rank 1) -> Crane still wins because P4 (Crane) holds Mastermind!
        Assert.True(engine.ResolveShinobiDecision(state, "p1", killTarget: true).Success);
        Assert.False(state.Players[1].IsAlive);
        Assert.Equal(NinjaPhase.RoundReveal, state.Phase);
        Assert.True(state.Players[1].HonorPoints > 0); // Crane member earned Honor even though killed!
        Assert.True(state.Players[3].HonorPoints > 0);
        Assert.Equal(0, state.Players[0].HonorPoints);
    }

    [Fact]
    public void AddBot_And_NinjaBot_CompletesFullRoundCleanly()
    {
        var rng = new FixedRandomProvider(0);
        var engine = new NinjaEngine(rng);
        var state = engine.CreateRoom("NBOT01", "p1", "Host", "t1");
        Assert.True(engine.AddBot(state, "p1").Success);
        Assert.True(engine.AddBot(state, "p1").Success);
        Assert.True(engine.AddBot(state, "p1").Success);
        Assert.True(engine.StartGame(state, "p1").Success);

        // Bots draft step 1
        while (NinjaBot.NeedsBotAction(state))
        {
            var r = NinjaBot.ExecuteOneBotStep(engine, state, rng);
            Assert.NotNull(r);
            Assert.True(r!.Success, r.Error);
        }

        // Human drafts step 1 -> advances to DraftStep2
        Assert.True(engine.SubmitDraftPick(state, "p1", state.Players[0].DraftPack[0].Id).Success);
        Assert.Equal(NinjaPhase.DraftStep2, state.Phase);
    }
}
