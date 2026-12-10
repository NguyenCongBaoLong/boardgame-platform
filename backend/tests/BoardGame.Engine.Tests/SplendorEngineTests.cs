using BoardGame.Engine;
using Xunit;

namespace BoardGame.Engine.Tests;

public class SplendorEngineTests
{
    private static SplendorRoomState CreateStartedRoom(int playerCount, int seed = 42)
    {
        var state = SplendorEngine.CreateRoom("SPL01", "p1", "Alice");
        for (var i = 2; i <= playerCount; i++)
            Assert.True(SplendorEngine.AddPlayer(state, $"p{i}", $"Player{i}").IsOk);
        Assert.True(SplendorEngine.StartGame(state, "p1", new Random(seed)).IsOk);
        return state;
    }

    [Fact]
    public void OfficialDeckAndSetup_Has90Cards_10Nobles_AndCorrectBankCounts()
    {
        var deck = SplendorEngine.BuildOfficialDeck();
        Assert.Equal(90, deck.Count);
        Assert.Equal(40, deck.Count(c => c.Tier == 1));
        Assert.Equal(30, deck.Count(c => c.Tier == 2));
        Assert.Equal(20, deck.Count(c => c.Tier == 3));
        Assert.Equal(10, SplendorEngine.BuildOfficialNobles().Count);

        var twoP = CreateStartedRoom(2);
        Assert.Equal(4, twoP.Bank[SplendorGem.White]);
        Assert.Equal(5, twoP.Bank[SplendorGem.Gold]);
        Assert.Equal(3, twoP.AvailableNobles.Count);

        var fourP = CreateStartedRoom(4);
        Assert.Equal(7, fourP.Bank[SplendorGem.Red]);
        Assert.Equal(5, fourP.AvailableNobles.Count);
    }

    [Fact]
    public void TakingGems_EnforcesRules_AndTriggersDiscardAbove10Tokens()
    {
        var state = CreateStartedRoom(2, seed: 10);

        // 2-player bank has 4 of each -> taking 2 same is allowed once (drops to 2)
        Assert.True(SplendorEngine.TakeTwoSameGems(state, "p1", SplendorGem.White).IsOk);
        Assert.Equal(2, state.Bank[SplendorGem.White]);

        // Now bank has only 2 White -> p2 cannot take 2 White
        Assert.False(SplendorEngine.TakeTwoSameGems(state, "p2", SplendorGem.White).IsOk);

        // Give p2 9 tokens, then take 3 different -> 12 tokens -> DiscardExcessTokens
        state.Players[1].Tokens[SplendorGem.Red] = 3;
        state.Players[1].Tokens[SplendorGem.Blue] = 3;
        state.Players[1].Tokens[SplendorGem.Green] = 3;

        Assert.True(SplendorEngine.TakeDifferentGems(
            state, "p2", [SplendorGem.White, SplendorGem.Blue, SplendorGem.Black]).IsOk);

        Assert.Equal(SplendorPhase.DiscardExcessTokens, state.Phase);
        Assert.Equal(12, state.Players[1].TotalTokens);

        Assert.True(SplendorEngine.DiscardToken(state, "p2", SplendorGem.Red).IsOk);
        Assert.Equal(SplendorPhase.DiscardExcessTokens, state.Phase);
        Assert.True(SplendorEngine.DiscardToken(state, "p2", SplendorGem.Red).IsOk);
        Assert.Equal(SplendorPhase.PlayerTurn, state.Phase);
        Assert.Equal(10, state.Players[1].TotalTokens);
        Assert.Equal(0, state.CurrentPlayerIndex);
    }

    [Fact]
    public void BuyCard_UsesBonusesAndGold_AndReturnsTokensToBank()
    {
        var state = CreateStartedRoom(2, seed: 15);
        var card = new SplendorCard("test-card", 1, SplendorGem.Blue, 2, 0, 0, 2, 2, 0);
        state.MarketTier1[0] = card;

        var p1 = state.Players[0];
        // Give p1 1 Green bonus card + 1 Green token + 1 Red token + 1 Gold token
        p1.PurchasedCards.Add(new SplendorCard("b1", 1, SplendorGem.Green, 0, 0, 0, 0, 0, 0));
        p1.Tokens[SplendorGem.Green] = 1;
        p1.Tokens[SplendorGem.Red] = 1;
        p1.Tokens[SplendorGem.Gold] = 1;

        var bankGreenBefore = state.Bank[SplendorGem.Green];
        var bankRedBefore = state.Bank[SplendorGem.Red];
        var bankGoldBefore = state.Bank[SplendorGem.Gold];

        Assert.True(SplendorEngine.BuyCard(state, "p1", "test-card").IsOk);

        Assert.Equal(0, p1.Tokens[SplendorGem.Green]);
        Assert.Equal(0, p1.Tokens[SplendorGem.Red]);
        Assert.Equal(0, p1.Tokens[SplendorGem.Gold]);
        Assert.Equal(bankGreenBefore + 1, state.Bank[SplendorGem.Green]);
        Assert.Equal(bankRedBefore + 1, state.Bank[SplendorGem.Red]);
        Assert.Equal(bankGoldBefore + 1, state.Bank[SplendorGem.Gold]);
        Assert.Equal(2, p1.PrestigePoints);
    }

    [Fact]
    public void ReserveBlindCard_HidesCardFromOtherPlayers_AndAwardsGold()
    {
        var state = CreateStartedRoom(2, seed: 22);
        Assert.True(SplendorEngine.ReserveCard(state, "p1", null, 2).IsOk);

        Assert.Single(state.Players[0].ReservedCards);
        Assert.Equal(1, state.Players[0].Tokens[SplendorGem.Gold]);
        Assert.Equal(4, state.Bank[SplendorGem.Gold]);

        // p1 sees their own blind reserved card, p2 does NOT
        var p1View = SplendorEngine.ToPlayerView(state, "p1");
        var p2View = SplendorEngine.ToPlayerView(state, "p2");

        Assert.NotNull(p1View.Players[0].ReservedCards[0].Card);
        Assert.False(p1View.Players[0].ReservedCards[0].IsBlindHidden);

        Assert.Null(p2View.Players[0].ReservedCards[0].Card);
        Assert.True(p2View.Players[0].ReservedCards[0].IsBlindHidden);
    }

    [Fact]
    public void MultipleEligibleNobles_PromptsPlayerChoice_AndFinalRoundCompletesEqually()
    {
        var state = CreateStartedRoom(2, seed: 30);
        state.AvailableNobles =
        [
            new("nb-a", "Noble A", 3, 1, 0, 0, 0, 0),
            new("nb-b", "Noble B", 3, 1, 0, 0, 0, 0)
        ];

        var freeCard = new SplendorCard("free-white", 3, SplendorGem.White, 12, 0, 0, 0, 0, 0);
        state.MarketTier3[0] = freeCard;

        Assert.True(SplendorEngine.BuyCard(state, "p1", "free-white").IsOk);
        // p1 qualifies for BOTH nobles -> must choose 1
        Assert.Equal(SplendorPhase.ChooseNoble, state.Phase);

        Assert.True(SplendorEngine.ChooseNoble(state, "p1", "nb-a").IsOk);
        Assert.Equal(15, state.Players[0].PrestigePoints);
        // Must trigger Final Round so p2 gets their equal turn!
        Assert.True(state.IsFinalRound);
        Assert.Equal(SplendorPhase.PlayerTurn, state.Phase);
        Assert.Equal(1, state.CurrentPlayerIndex);

        // p2 takes gems -> round wraps to seat 0 -> GameOver, p1 wins
        Assert.True(SplendorEngine.TakeDifferentGems(
            state, "p2", [SplendorGem.White, SplendorGem.Blue, SplendorGem.Green]).IsOk);
        Assert.Equal(SplendorPhase.GameOver, state.Phase);
        Assert.Equal("p1", state.WinnerPlayerId);
    }

    [Fact]
    public void FullBotGame_CompletesCleanlyToWinner()
    {
        var state = SplendorEngine.CreateRoom("SPLBOT", "host", "Host");
        Assert.True(SplendorEngine.AddBot(state, "host").IsOk);
        Assert.True(SplendorEngine.AddBot(state, "host").IsOk);
        state.Players[0].IsBot = true;

        Assert.True(SplendorEngine.StartGame(state, "host", new Random(77)).IsOk);

        var rng = new Random(88);
        var safety = 0;
        while (state.Phase != SplendorPhase.GameOver && safety++ < 600)
        {
            Assert.True(SplendorEngine.StepOneBotAction(state, rng));
        }

        Assert.Equal(SplendorPhase.GameOver, state.Phase);
        Assert.NotNull(state.WinnerPlayerId);
    }
}
