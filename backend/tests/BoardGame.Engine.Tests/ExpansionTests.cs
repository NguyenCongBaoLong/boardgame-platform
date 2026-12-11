using BoardGame.Engine;
using BoardGame.Engine.Bang;
using BoardGame.Engine.Cards;
using BoardGame.Engine.Models;
using Xunit;

namespace BoardGame.Engine.Tests;

public class ExpansionTests
{
    private sealed class FixedRandomProvider(int value = 0) : IRandomProvider
    {
        public int Next(int maxValue) => maxValue <= 0 ? 0 : value % maxValue;
    }

    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    // ===== EXPLODING KITTENS EXPANSIONS =====

    [Fact]
    public void EK_ImplodingAndStreakingExpansions_InjectExpansionCardsOnStart()
    {
        var engine = new ExplodingKittensEngine(new FixedRandomProvider(3), () => Now);
        var state = engine.CreateRoom("EXP1", "p1", "Alice", "t1");
        engine.JoinRoom(state, "p2", "Bob", "t2");
        engine.JoinRoom(state, "p3", "Carol", "t3");

        var start = engine.StartGame(state, "p1", ["ek-imploding", "ek-streaking"]);
        Assert.True(start.Success);

        var allCards = state.DrawPile.Concat(state.Players.SelectMany(p => p.Hand)).ToList();
        Assert.Contains(allCards, c => c.Type == CardType.ImplodingKitten);
        Assert.Contains(allCards, c => c.Type == CardType.Reverse);
        Assert.Contains(allCards, c => c.Type == CardType.DrawFromTheBottom);
        Assert.Contains(allCards, c => c.Type == CardType.FeralCat);
        Assert.Contains(allCards, c => c.Type == CardType.StreakingKitten);
        Assert.Contains(allCards, c => c.Type == CardType.SuperSkip);
        Assert.Contains(allCards, c => c.Type == CardType.SwapTopAndBottom);
        Assert.Contains(allCards, c => c.Type == CardType.SeeTheFuture5x);
    }

    [Fact]
    public void EK_ImplodingKitten_FirstDrawFlipsFaceUp_SecondDrawExplodesIgnoringDefuse()
    {
        var engine = new ExplodingKittensEngine(new FixedRandomProvider(0), () => Now);
        var state = engine.CreateRoom("EXP2", "p1", "Alice", "t1");
        engine.JoinRoom(state, "p2", "Bob", "t2");
        engine.StartGame(state, "p1", ["ek-imploding"]);

        state.CurrentTurnPlayerIndex = 0;
        var p1 = state.Players[0];
        if (!p1.Hand.Any(c => c.Type == CardType.Defuse))
        {
            p1.Hand.Add(new Card("def-1", CardType.Defuse));
        }

        state.ImplodingKittenFaceUp = false;
        state.DrawPile.Insert(0, new Card("imp-1", CardType.ImplodingKitten));

        // 1st draw: flips face-up and lets p1 choose where to reinsert it (without consuming Defuse!)
        var defuseCountBefore = p1.Hand.Count(c => c.Type == CardType.Defuse);
        var draw1 = engine.DrawCard(state, "p1");
        Assert.True(draw1.Success);
        Assert.True(state.ImplodingKittenFaceUp);
        Assert.Equal(GamePhase.PendingChoiceDefuse, state.Phase);
        Assert.Equal(defuseCountBefore, p1.Hand.Count(c => c.Type == CardType.Defuse));
        Assert.True(p1.IsAlive);

        // p1 reinserts the face-up ImplodingKitten on top (index 0) for p2!
        var reinsert = engine.ReinsertExplodingKitten(state, "p1", 0);
        Assert.True(reinsert.Success);
        Assert.Equal(GamePhase.TurnActionWindow, state.Phase);

        var p2 = state.Players[1];
        if (!p2.Hand.Any(c => c.Type == CardType.Defuse))
        {
            p2.Hand.Add(new Card("def-2", CardType.Defuse));
        }

        // 2nd draw: unblockable explosion even though p2 has Defuse!
        var draw2 = engine.DrawCard(state, "p2");
        Assert.True(draw2.Success);
        Assert.False(p2.IsAlive);
        Assert.Equal(GamePhase.GameOver, state.Phase);
        Assert.Equal("p1", state.WinnerPlayerId);
    }

    [Fact]
    public void EK_StreakingKitten_HoldsExplodingKittenSafelyInHand()
    {
        var engine = new ExplodingKittensEngine(new FixedRandomProvider(0), () => Now);
        var state = engine.CreateRoom("EXP3", "p1", "Alice", "t1");
        engine.JoinRoom(state, "p2", "Bob", "t2");
        engine.StartGame(state, "p1", ["ek-streaking"]);

        state.CurrentTurnPlayerIndex = 0;
        var p1 = state.Players[0];
        p1.Hand.RemoveAll(c => c.Type == CardType.Defuse || c.Type == CardType.ExplodingKitten);
        p1.Hand.Add(new Card("streak-1", CardType.StreakingKitten));
        state.DrawPile.Insert(0, new Card("bomb-1", CardType.ExplodingKitten));

        var draw = engine.DrawCard(state, "p1");
        Assert.True(draw.Success);
        Assert.True(p1.IsAlive);
        Assert.Contains(p1.Hand, c => c.Type == CardType.ExplodingKitten);
        Assert.Equal(GamePhase.TurnActionWindow, state.Phase);
    }

    [Fact]
    public void EK_Reverse_SuperSkip_SwapTopAndBottom_FeralCatCombo_WorkCorrectly()
    {
        var engine = new ExplodingKittensEngine(new FixedRandomProvider(0), () => Now);
        var state = engine.CreateRoom("EXP4", "p1", "Alice", "t1");
        engine.JoinRoom(state, "p2", "Bob", "t2");
        engine.JoinRoom(state, "p3", "Carol", "t3");
        engine.StartGame(state, "p1", ["ek-imploding", "ek-streaking"]);

        // 1. Reverse flips TurnDirection from +1 to -1 and moves turn from p1 (0) to p3 (2)
        state.CurrentTurnPlayerIndex = 0;
        state.TurnDirection = 1;
        var revCard = new Card("rev-1", CardType.Reverse);
        state.Players[0].Hand.Add(revCard);
        Assert.True(engine.PlayCards(state, "p1", [revCard.Id]).Success);
        Assert.True(engine.ResolveReactionWindow(state).Success);
        Assert.Equal(-1, state.TurnDirection);
        Assert.Equal(2, state.CurrentTurnPlayerIndex);

        // 2. SuperSkip clears stacked draws (e.g., 4 remaining draws) in one go
        state.RemainingDrawsForCurrentTurn = 4;
        var superSkip = new Card("sskip-1", CardType.SuperSkip);
        state.Players[2].Hand.Add(superSkip);
        Assert.True(engine.PlayCards(state, "p3", [superSkip.Id]).Success);
        Assert.True(engine.ResolveReactionWindow(state).Success);
        Assert.Equal(1, state.CurrentTurnPlayerIndex); // p3 (2) -> -1 -> p2 (1)
        Assert.Equal(1, state.RemainingDrawsForCurrentTurn);

        // 3. SwapTopAndBottom swaps first and last card of DrawPile
        var topBefore = state.DrawPile[0].Id;
        var bottomBefore = state.DrawPile[^1].Id;
        var swapCard = new Card("swap-1", CardType.SwapTopAndBottom);
        state.Players[1].Hand.Add(swapCard);
        Assert.True(engine.PlayCards(state, "p2", [swapCard.Id]).Success);
        Assert.True(engine.ResolveReactionWindow(state).Success);
        Assert.Equal(bottomBefore, state.DrawPile[0].Id);
        Assert.Equal(topBefore, state.DrawPile[^1].Id);

        // 4. FeralCat + TacoCat forms a valid 2-of-a-kind combo
        var feral = new Card("feral-1", CardType.FeralCat);
        var taco = new Card("taco-1", CardType.TacoCat);
        state.Players[1].Hand.Add(feral);
        state.Players[1].Hand.Add(taco);
        var comboRes = engine.PlayCards(state, "p2", [feral.Id, taco.Id]);
        Assert.True(comboRes.Success);
        Assert.Equal(PendingActionKind.TwoOfAKindSteal, state.PendingAction?.Kind);
    }

    // ===== BANG! DODGE CITY EXPANSION =====

    [Fact]
    public void Bang_DodgeCity_InjectsCardsAndHandlesDodgeWhiskyPonyExpress()
    {
        var engine = new BangEngine(new FixedRandomProvider(0), () => Now);
        var state = engine.CreateRoom("BGDC1", "p1", "Alice", "t1");
        engine.JoinRoom(state, "p2", "Bob", "t2");
        engine.JoinRoom(state, "p3", "Carol", "t3");
        engine.JoinRoom(state, "p4", "Dave", "t4");

        var start = engine.StartGame(state, "p1", ["bang-dodge"]);
        Assert.True(start.Success);

        var allCards = state.DrawPile.Concat(state.Players.SelectMany(p => p.Hand)).ToList();
        Assert.Contains(allCards, c => c.Type == BangCardType.Dodge);
        Assert.Contains(allCards, c => c.Type == BangCardType.Punch);
        Assert.Contains(allCards, c => c.Type == BangCardType.Springfield);
        Assert.Contains(allCards, c => c.Type == BangCardType.Whisky);
        Assert.Contains(allCards, c => c.Type == BangCardType.PonyExpress);
        Assert.Contains(allCards, c => c.Type == BangCardType.Brawl);

        var current = state.Players[state.CurrentTurnPlayerIndex];
        var victim = state.Players[(state.CurrentTurnPlayerIndex + 1) % state.Players.Count];

        // Whisky heals +2 HP
        current.Hp = 1;
        var whisky = new BangCard("whisky-1", BangCardType.Whisky, BangSuit.Hearts, 12);
        current.Hand.Add(whisky);
        Assert.True(engine.PlayCard(state, current.PlayerId, whisky.Id).Success);
        Assert.Equal(3, current.Hp);

        // PonyExpress draws 3 cards
        var handBefore = current.Hand.Count;
        var pony = new BangCard("pony-1", BangCardType.PonyExpress, BangSuit.Diamonds, 12);
        current.Hand.Add(pony);
        Assert.True(engine.PlayCard(state, current.PlayerId, pony.Id).Success);
        Assert.Equal(handBefore + 3, current.Hand.Count);

        // Springfield hits any target and Dodge blocks it + draws 1 card!
        var springfield = new BangCard("spring-1", BangCardType.Springfield, BangSuit.Spades, 13);
        var dodge = new BangCard("dodge-1", BangCardType.Dodge, BangSuit.Diamonds, 7);
        current.Hand.Add(springfield);
        victim.Hand.Add(dodge);
        victim.Character = BangCharacterId.WillyTheKid; // ensure no ApacheKid immunity
        var victimHandBefore = victim.Hand.Count;

        Assert.True(engine.PlayCard(state, current.PlayerId, springfield.Id, victim.PlayerId).Success);
        Assert.Equal(BangPhase.PendingResponse, state.Phase);

        Assert.True(engine.RespondPlayCard(state, victim.PlayerId, dodge.Id).Success);
        Assert.Equal(BangPhase.TurnPlay, state.Phase);
        // Victim spent 1 Dodge and drew 1 replacement card -> hand count unchanged
        Assert.Equal(victimHandBefore, victim.Hand.Count);
    }

    [Fact]
    public void Bang_DodgeCity_Characters_ElenaFuente_MollyStark_ApacheKid_Work()
    {
        var engine = new BangEngine(new FixedRandomProvider(0), () => Now);
        var state = engine.CreateRoom("BGDC2", "p1", "Alice", "t1");
        engine.JoinRoom(state, "p2", "Bob", "t2");
        engine.JoinRoom(state, "p3", "Carol", "t3");
        engine.JoinRoom(state, "p4", "Dave", "t4");
        engine.StartGame(state, "p1", ["bang-dodge"]);

        var actor = state.Players[state.CurrentTurnPlayerIndex];
        var target = state.Players[(state.CurrentTurnPlayerIndex + 1) % state.Players.Count];

        // 1. Apache Kid is immune to Diamonds BANG!
        target.Character = BangCharacterId.ApacheKid;
        var diamondBang = new BangCard("dbang-1", BangCardType.Bang, BangSuit.Diamonds, 10);
        actor.Hand.Add(diamondBang);
        Assert.True(engine.PlayCard(state, actor.PlayerId, diamondBang.Id, target.PlayerId).Success);
        Assert.Equal(BangPhase.TurnPlay, state.Phase); // Blocked by Apache Kid

        // 2. Elena Fuente can use ANY card (e.g. Beer) as Missed!
        target.Character = BangCharacterId.ElenaFuente;
        var spadePunch = new BangCard("punch-1", BangCardType.Punch, BangSuit.Spades, 10);
        var beerAsMissed = new BangCard("beer-1", BangCardType.Beer, BangSuit.Clubs, 6);
        actor.Hand.Add(spadePunch);
        target.Hand.Add(beerAsMissed);
        Assert.True(engine.PlayCard(state, actor.PlayerId, spadePunch.Id, target.PlayerId).Success);
        Assert.Equal(BangPhase.PendingResponse, state.Phase);
        Assert.True(engine.RespondPlayCard(state, target.PlayerId, beerAsMissed.Id).Success);
        Assert.Equal(BangPhase.TurnPlay, state.Phase);

        // 3. Molly Stark draws 1 card when playing Missed! out of turn
        target.Character = BangCharacterId.MollyStark;
        var spadeSpringfield = new BangCard("spring-2", BangCardType.Springfield, BangSuit.Spades, 13);
        var missed = new BangCard("missed-1", BangCardType.Missed, BangSuit.Clubs, 5);
        actor.Hand.Add(spadeSpringfield);
        target.Hand.Add(missed);
        var handCountWithMissed = target.Hand.Count;
        Assert.True(engine.PlayCard(state, actor.PlayerId, spadeSpringfield.Id, target.PlayerId).Success);
        Assert.True(engine.RespondPlayCard(state, target.PlayerId, missed.Id).Success);
        Assert.Equal(handCountWithMissed, target.Hand.Count); // spent 1 Missed, drew 1 from Molly Stark
    }
}
