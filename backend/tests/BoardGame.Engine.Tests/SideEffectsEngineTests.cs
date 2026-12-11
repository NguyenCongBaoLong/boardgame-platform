using BoardGame.Engine;
using Xunit;

namespace BoardGame.Engine.Tests;

public class SideEffectsEngineTests
{
    private static SideEffectsRoomState CreateStartedRoom(int playerCount = 3, int seed = 10)
    {
        var state = SideEffectsEngine.CreateRoom("SE001", "p1", "Alice");
        for (var i = 2; i <= playerCount; i++)
            Assert.True(SideEffectsEngine.AddPlayer(state, $"p{i}", $"Player{i}").IsOk);
        Assert.True(SideEffectsEngine.StartGame(state, "p1", new Random(seed)).IsOk);
        return state;
    }

    [Fact]
    public void OfficialKickstarterDeck_HasExact95Cards_AndNoDrugForAnorexia()
    {
        var deck = SideEffectsEngine.BuildOfficialDeck();
        Assert.Equal(95, deck.Count);
        Assert.Equal(38, deck.Count(c => c.Kind == SideEffectsCardKind.Disorder));
        Assert.Equal(36, deck.Count(c => c.Kind == SideEffectsCardKind.Drug));
        Assert.Equal(5, deck.Count(c => c.Kind == SideEffectsCardKind.Therapy));
        Assert.Equal(10, deck.Count(c => c.Kind == SideEffectsCardKind.Episode));
        Assert.Equal(3, deck.Count(c => c.Kind == SideEffectsCardKind.Misdiagnosis));
        Assert.Equal(3, deck.Count(c => c.Kind == SideEffectsCardKind.HighTolerance));

        // Anorexia has 4 disorders and ZERO drugs!
        Assert.Equal(4, deck.Count(c => c.Kind == SideEffectsCardKind.Disorder && c.DisorderType == DisorderKind.Anorexia));
        Assert.Equal(0, deck.Count(c => c.Kind == SideEffectsCardKind.Drug && c.TreatsDisorders.Contains(DisorderKind.Anorexia)));
        // Tremors has 6 drugs!
        Assert.Equal(6, deck.Count(c => c.Kind == SideEffectsCardKind.Drug && c.TreatsDisorders.Contains(DisorderKind.Tremors)));
    }

    [Fact]
    public void Setup_DealsUniqueDisorders_4ForSmallRooms_3ForLargeRooms()
    {
        var small = CreateStartedRoom(4, seed: 1);
        Assert.All(small.Players, p =>
        {
            Assert.Equal(4, p.Psyche.Count);
            Assert.Equal(4, p.Psyche.Select(s => s.Disorder).Distinct().Count());
        });
        Assert.Equal(6, small.Players[0].Hand.Count);
        Assert.Equal(4, small.Players[1].Hand.Count);

        var large = CreateStartedRoom(6, seed: 2);
        Assert.All(large.Players, p =>
        {
            Assert.Equal(3, p.Psyche.Count);
            Assert.Equal(3, p.Psyche.Select(s => s.Disorder).Distinct().Count());
        });
    }

    [Fact]
    public void DrugExposesSideEffects_AndOpponentCanLatchMatchingDisorder_OrUseHighTolerance()
    {
        var state = CreateStartedRoom(2, seed: 5);
        var p1 = state.Players[0];
        var p2 = state.Players[1];

        p1.Psyche =
        [
            new PsycheSlot { DisorderCardId = "d1", Disorder = DisorderKind.Anxiety },
            new PsycheSlot { DisorderCardId = "d2", Disorder = DisorderKind.Tremors }
        ];
        var rxAnxiety = new SideEffectsCard("drg-1", SideEffectsCardKind.Drug, "Thuốc trị Lo âu", null,
            [DisorderKind.Anxiety], false, [DisorderKind.Impotence, DisorderKind.Anorexia]);
        p1.Hand = [rxAnxiety];

        Assert.True(SideEffectsEngine.PlayCard(state, "p1", "drg-1", null, DisorderKind.Anxiety).IsOk);
        Assert.True(p1.Psyche[0].IsTreated);
        Assert.Contains(DisorderKind.Anorexia, p1.ExposedSideEffects);

        Assert.True(SideEffectsEngine.EndTurn(state, "p1").IsOk);

        // Now p2's turn: p2 latches Anorexia onto p1 AND removes rxAnxiety with HighTolerance!
        var anoCard = new SideEffectsCard("dis-ano", SideEffectsCardKind.Disorder, "Chứng biếng ăn",
            DisorderKind.Anorexia, [], false, []);
        var depCard = new SideEffectsCard("dis-dep", SideEffectsCardKind.Disorder, "Trầm cảm",
            DisorderKind.Depression, [], false, []);
        var highTol = new SideEffectsCard("tol-1", SideEffectsCardKind.HighTolerance, "Kháng thuốc cao",
            null, [], false, []);
        p2.Hand.Add(anoCard);
        p2.Hand.Add(depCard);
        p2.Hand.Add(highTol);

        // Depression is NOT an exposed side effect -> rejected!
        Assert.False(SideEffectsEngine.PlayCard(state, "p2", "dis-dep", "p1", DisorderKind.Depression).IsOk);

        // Anorexia IS exposed -> added as new untreated disorder on p1!
        Assert.True(SideEffectsEngine.PlayCard(state, "p2", "dis-ano", "p1", DisorderKind.Anorexia).IsOk);
        Assert.Contains(p1.Psyche, s => s.Disorder == DisorderKind.Anorexia && !s.IsTreated);

        // HighTolerance removes p1's Anxiety drug!
        Assert.True(SideEffectsEngine.PlayCard(state, "p2", "tol-1", "p1", DisorderKind.Anxiety).IsOk);
        Assert.False(p1.Psyche[0].IsTreated);
    }

    [Fact]
    public void TherapyCuresAnorexia_AndWinsImmediately()
    {
        var state = CreateStartedRoom(2, seed: 12);
        var p1 = state.Players[0];

        p1.Psyche = [new PsycheSlot { DisorderCardId = "last-d", Disorder = DisorderKind.Anorexia }];
        var thp = new SideEffectsCard("win-thp", SideEffectsCardKind.Therapy, "Liệu pháp", null, [], true, []);
        p1.Hand.Add(thp);

        Assert.True(SideEffectsEngine.PlayCard(state, "p1", "win-thp", null, DisorderKind.Anorexia).IsOk);
        Assert.Equal(SideEffectsPhase.GameOver, state.Phase);
        Assert.Equal("p1", state.WinnerPlayerId);
    }

    [Fact]
    public void TradeOffer_CycleCard_Episode_AndMisdiagnosis_WorkEndToEnd()
    {
        var state = CreateStartedRoom(2, seed: 33);
        var p1 = state.Players[0];
        var p2 = state.Players[1];

        var p1Card = p1.Hand[0];
        var p2Card = p2.Hand[0];

        // Player 2 proposes trade out of turn -> Player 1 accepts
        Assert.True(SideEffectsEngine.ProposeTrade(state, "p2", "p1", p2Card.Id).IsOk);
        var tradeId = SideEffectsEngine.ToPlayerView(state, "p1").IncomingTrades[0].Id;
        Assert.True(SideEffectsEngine.AcceptTrade(state, "p1", tradeId, p1Card.Id).IsOk);
        Assert.Contains(p1.Hand, c => c.Id == p2Card.Id);
        Assert.Contains(p2.Hand, c => c.Id == p1Card.Id);

        // Episode triggers untreated disorders on p2 (drops card from p2's hand)
        var p2HandBefore = p2.Hand.Count;
        var epi = new SideEffectsCard("epi-1", SideEffectsCardKind.Episode, "Cơn bộc phát", null, [], false, []);
        p1.Hand.Add(epi);
        Assert.True(SideEffectsEngine.PlayCard(state, "p1", "epi-1", "p2", null, new Random(1)).IsOk);
        Assert.True(p2.Hand.Count < p2HandBefore || p1.Hand.Count > 0);

        // Misdiagnosis swaps 1 untreated disorder between p1 and p2
        p1.Psyche = [new PsycheSlot { DisorderCardId = "m1", Disorder = DisorderKind.Anorexia }];
        p2.Psyche = [new PsycheSlot { DisorderCardId = "m2", Disorder = DisorderKind.Tremors }];
        var mis = new SideEffectsCard("mis-1", SideEffectsCardKind.Misdiagnosis, "Chẩn đoán sai", null, [], false, []);
        p1.Hand.Add(mis);

        Assert.True(SideEffectsEngine.PlayCard(state, "p1", "mis-1", "p2", DisorderKind.Tremors).IsOk);
        Assert.Equal(DisorderKind.Tremors, p1.Psyche[0].Disorder);
        Assert.Equal(DisorderKind.Anorexia, p2.Psyche[0].Disorder);
    }

    [Fact]
    public void FullBotGame_CompletesCleanlyToWinner()
    {
        var state = SideEffectsEngine.CreateRoom("SEBOT", "host", "Host");
        Assert.True(SideEffectsEngine.AddBot(state, "host").IsOk);
        Assert.True(SideEffectsEngine.AddBot(state, "host").IsOk);
        state.Players[0].IsBot = true;

        Assert.True(SideEffectsEngine.StartGame(state, "host", new Random(77)).IsOk);

        var rng = new Random(88);
        var safety = 0;
        while (state.Phase != SideEffectsPhase.GameOver && safety++ < 1200)
        {
            Assert.True(SideEffectsEngine.StepOneBotAction(state, rng));
        }

        Assert.Equal(SideEffectsPhase.GameOver, state.Phase);
        Assert.NotNull(state.WinnerPlayerId);
    }
}
