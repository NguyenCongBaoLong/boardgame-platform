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
    public void Setup_DealsUniqueDisorders_4ForSmallRooms_3ForLargeRooms()
    {
        var small = CreateStartedRoom(4, seed: 1);
        Assert.All(small.Players, p =>
        {
            Assert.Equal(4, p.Psyche.Count);
            Assert.Equal(4, p.Psyche.Select(s => s.Disorder).Distinct().Count());
        });
        // First player already drew 2 cards on top of 4 starting cards = 6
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
    public void DrugExposesSideEffects_AndOpponentCanLatchMatchingDisorder()
    {
        var state = CreateStartedRoom(2, seed: 5);
        var p1 = state.Players[0];
        var p2 = state.Players[1];

        p1.Psyche =
        [
            new PsycheSlot { DisorderCardId = "d1", Disorder = DisorderKind.Anxiety },
            new PsycheSlot { DisorderCardId = "d2", Disorder = DisorderKind.Mania }
        ];
        var calmox = new SideEffectsCard("drg-1", SideEffectsCardKind.Drug, "Calmox", null,
            [DisorderKind.Anxiety], false, [DisorderKind.Depression]);
        p1.Hand = [calmox];

        Assert.True(SideEffectsEngine.PlayCard(state, "p1", "drg-1", null, DisorderKind.Anxiety).IsOk);
        Assert.True(p1.Psyche[0].IsTreated);
        Assert.Contains(DisorderKind.Depression, p1.ExposedSideEffects);

        Assert.True(SideEffectsEngine.EndTurn(state, "p1").IsOk);

        // Now p2's turn: p2 plays Depression onto p1 -> succeeds!
        var depCard = new SideEffectsCard("dis-dep", SideEffectsCardKind.Disorder, "Trầm Cảm",
            DisorderKind.Depression, [], false, []);
        var insCard = new SideEffectsCard("dis-ins", SideEffectsCardKind.Disorder, "Mất Ngủ",
            DisorderKind.Insomnia, [], false, []);
        p2.Hand.Add(depCard);
        p2.Hand.Add(insCard);

        // Insomnia is NOT an exposed side effect of Calmox -> rejected!
        Assert.False(SideEffectsEngine.PlayCard(state, "p2", "dis-ins", "p1", DisorderKind.Insomnia).IsOk);

        // Depression IS exposed -> added as new untreated disorder on p1!
        Assert.True(SideEffectsEngine.PlayCard(state, "p2", "dis-dep", "p1", DisorderKind.Depression).IsOk);
        Assert.Equal(2, p1.UntreatedCount);
        Assert.Contains(p1.Psyche, s => s.Disorder == DisorderKind.Depression && !s.IsTreated);
    }

    [Fact]
    public void TherapyCuresLastDisorder_WinsImmediately_AndExcessHandRequiresDiscard()
    {
        var state = CreateStartedRoom(2, seed: 12);
        var p1 = state.Players[0];

        // Test excess hand discard
        p1.Hand.Add(new SideEffectsCard("x1", SideEffectsCardKind.Therapy, "Trị Liệu", null, [], true, []));
        p1.Hand.Add(new SideEffectsCard("x2", SideEffectsCardKind.Therapy, "Trị Liệu", null, [], true, []));
        Assert.True(p1.Hand.Count > SideEffectsEngine.MaxHandSize);
        Assert.True(SideEffectsEngine.EndTurn(state, "p1").IsOk);
        Assert.Equal(SideEffectsPhase.DiscardExcess, state.Phase);

        while (state.Phase == SideEffectsPhase.DiscardExcess)
        {
            Assert.True(SideEffectsEngine.DiscardCard(state, "p1", p1.Hand[0].Id).IsOk);
        }
        Assert.Equal(SideEffectsPhase.PlayerTurn, state.Phase);
        Assert.Equal(1, state.CurrentPlayerIndex);

        // Now p2 has 1 untreated disorder + Therapy -> wins immediately!
        var p2 = state.Players[1];
        p2.Psyche = [new PsycheSlot { DisorderCardId = "last-d", Disorder = DisorderKind.Insomnia }];
        var thp = new SideEffectsCard("win-thp", SideEffectsCardKind.Therapy, "Trị Liệu", null, [], true, []);
        p2.Hand.Add(thp);

        Assert.True(SideEffectsEngine.PlayCard(state, "p2", "win-thp", null, DisorderKind.Insomnia).IsOk);
        Assert.Equal(SideEffectsPhase.GameOver, state.Phase);
        Assert.Equal("p2", state.WinnerPlayerId);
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
        while (state.Phase != SideEffectsPhase.GameOver && safety++ < 800)
        {
            Assert.True(SideEffectsEngine.StepOneBotAction(state, rng));
        }

        Assert.Equal(SideEffectsPhase.GameOver, state.Phase);
        Assert.NotNull(state.WinnerPlayerId);
    }

    [Fact]
    public void TradeOffer_CycleCard_AndMisdiagnosis_WorkEndToEnd()
    {
        var state = CreateStartedRoom(2, seed: 33);
        var p1 = state.Players[0];
        var p2 = state.Players[1];

        var p1Card = p1.Hand[0];
        var p2Card = p2.Hand[0];

        // Player 2 (even out of turn!) proposes a trade to Player 1
        Assert.True(SideEffectsEngine.ProposeTrade(state, "p2", "p1", p2Card.Id).IsOk);
        var p1View = SideEffectsEngine.ToPlayerView(state, "p1");
        Assert.Single(p1View.IncomingTrades);
        var tradeId = p1View.IncomingTrades[0].Id;

        // Player 1 accepts and swaps p1Card <-> p2Card
        Assert.True(SideEffectsEngine.AcceptTrade(state, "p1", tradeId, p1Card.Id).IsOk);
        Assert.Contains(p1.Hand, c => c.Id == p2Card.Id);
        Assert.Contains(p2.Hand, c => c.Id == p1Card.Id);

        // Player 1 cycles 1 card with the draw pile (costs 1 play)
        var handBefore = p1.Hand.Count;
        var playsBefore = state.PlaysRemaining;
        Assert.True(SideEffectsEngine.CycleCard(state, "p1", p1.Hand[0].Id).IsOk);
        Assert.Equal(handBefore, p1.Hand.Count);
        Assert.Equal(playsBefore - 1, state.PlaysRemaining);

        // Misdiagnosis swaps 1 untreated disorder between p1 and p2
        p1.Psyche = [new PsycheSlot { DisorderCardId = "m1", Disorder = DisorderKind.Anxiety }];
        p2.Psyche = [new PsycheSlot { DisorderCardId = "m2", Disorder = DisorderKind.Amnesia }];
        var mis = new SideEffectsCard("mis-1", SideEffectsCardKind.Misdiagnosis, "Chẩn Đoán Nhầm", null, [], false, []);
        p1.Hand.Add(mis);

        Assert.True(SideEffectsEngine.PlayCard(state, "p1", "mis-1", "p2", DisorderKind.Amnesia).IsOk);
        Assert.Equal(DisorderKind.Amnesia, p1.Psyche[0].Disorder);
        Assert.Equal(DisorderKind.Anxiety, p2.Psyche[0].Disorder);
    }
}
