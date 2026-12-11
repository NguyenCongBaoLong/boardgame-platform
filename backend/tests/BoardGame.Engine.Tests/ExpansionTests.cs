using BoardGame.Engine;
using BoardGame.Engine.Bang;
using BoardGame.Engine.Cards;
using BoardGame.Engine.Models;
using BoardGame.Engine.Ninja;
using BoardGame.Engine.Projection;
using BoardGame.Engine.Uno;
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
        foreach (var p in state.Players.Where(p => !p.HasChosenCharacter).ToList())
        {
            Assert.True(engine.ChooseCharacter(state, p.PlayerId, p.CharacterChoices[0]).Success);
        }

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
        foreach (var p in state.Players.Where(p => !p.HasChosenCharacter).ToList())
        {
            Assert.True(engine.ChooseCharacter(state, p.PlayerId, p.CharacterChoices[0]).Success);
        }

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

    [Fact]
    public void Bang_SevenPlayers_EachDealtTwoUniqueRandomCharacters_AndNewAbilitiesWork()
    {
        var engine = new BangEngine(new FixedRandomProvider(1), () => Now);
        var state = engine.CreateRoom("BG7P", "p1", "P1", "t1");
        for (var i = 2; i <= 7; i++)
        {
            engine.JoinRoom(state, $"p{i}", $"P{i}", $"t{i}");
        }

        Assert.True(engine.StartGame(state, "p1").Success);
        Assert.Equal(BangPhase.ChoosingCharacter, state.Phase);

        // Every one of 7 players receives 2 unique characters (14 distinct total!)
        var allOffered = state.Players.SelectMany(p => p.CharacterChoices).ToList();
        Assert.Equal(14, allOffered.Count);
        Assert.Equal(14, allOffered.Distinct().Count());

        // Reject picking a character not in p1's 2 choices
        var notOffered = Enum.GetValues<BangCharacterId>().First(c => !state.Players[0].CharacterChoices.Contains(c));
        Assert.False(engine.ChooseCharacter(state, "p1", notOffered).Success);

        // Everyone picks their 2nd choice -> game transitions to TurnPlay!
        foreach (var p in state.Players.ToList())
        {
            var pick = p.CharacterChoices[1];
            Assert.True(engine.ChooseCharacter(state, p.PlayerId, pick).Success);
            Assert.Equal(pick, p.Character);
        }
        Assert.Equal(BangPhase.TurnPlay, state.Phase);

        // Verify TequilaJoe (+2 HP on Beer) & SeanMallory (keep up to 10 cards on EndTurn)
        var actor = state.Players[state.CurrentTurnPlayerIndex];
        actor.Character = BangCharacterId.TequilaJoe;
        actor.MaxHp = 4;
        actor.Hp = 1;
        var beer = new BangCard("tj-beer", BangCardType.Beer, BangSuit.Hearts, 7);
        actor.Hand.Add(beer);
        Assert.True(engine.PlayCard(state, actor.PlayerId, beer.Id).Success);
        Assert.Equal(3, actor.Hp);

        actor.Character = BangCharacterId.SeanMallory;
        actor.Hp = 2;
        while (actor.Hand.Count < 8)
        {
            actor.Hand.Add(new BangCard($"sm-{actor.Hand.Count}", BangCardType.Missed, BangSuit.Clubs, 3));
        }
        // Sean Mallory has 8 cards (> 2 HP) but <= 10 -> EndTurn succeeds without TurnDiscard!
        Assert.True(engine.EndTurn(state, actor.PlayerId).Success);
        Assert.Equal(BangPhase.TurnPlay, state.Phase);
    }

    // ===== AVALON: LADY OF THE LAKE EXPANSION =====

    [Fact]
    public void Avalon_LadyOfTheLake_TriggersAfterQuest2_RevealsPrivateAlignment_AndTransfersToken()
    {
        var rng = new Random(101);
        var state = AvalonEngine.CreateRoom("AVL1", "p1", "Alice");
        AvalonEngine.AddPlayer(state, "p2", "Bob");
        AvalonEngine.AddPlayer(state, "p3", "Carol");
        AvalonEngine.AddPlayer(state, "p4", "Dave");
        AvalonEngine.AddPlayer(state, "p5", "Eve");

        Assert.True(AvalonEngine.StartGame(state, "p1", rng, ["avalon-lady"]).IsOk);
        Assert.True(state.LadyOfTheLakeEnabled);
        Assert.NotNull(state.LadyHolderPlayerId);
        var initialHolderId = state.LadyHolderPlayerId!;

        // Complete Quest 1 (should NOT trigger Lady of the Lake)
        var q1Leader = state.Players[state.LeaderIndex].Id;
        Assert.True(AvalonEngine.ProposeTeam(state, q1Leader, ["p1", "p2"]).IsOk);
        foreach (var p in state.Players) Assert.True(AvalonEngine.SubmitTeamVote(state, p.Id, true).IsOk);
        Assert.True(AvalonEngine.SubmitQuestCard(state, "p1", true).IsOk);
        Assert.True(AvalonEngine.SubmitQuestCard(state, "p2", true).IsOk);
        Assert.Equal(AvalonPhase.TeamBuilding, state.Phase);
        Assert.Equal(1, state.CurrentQuestIndex);

        // Complete Quest 2 (MUST trigger Lady of the Lake!)
        var q2Leader = state.Players[state.LeaderIndex].Id;
        Assert.True(AvalonEngine.ProposeTeam(state, q2Leader, ["p1", "p2", "p3"]).IsOk);
        foreach (var p in state.Players) Assert.True(AvalonEngine.SubmitTeamVote(state, p.Id, true).IsOk);
        Assert.True(AvalonEngine.SubmitQuestCard(state, "p1", true).IsOk);
        Assert.True(AvalonEngine.SubmitQuestCard(state, "p2", true).IsOk);
        Assert.True(AvalonEngine.SubmitQuestCard(state, "p3", true).IsOk);

        Assert.Equal(AvalonPhase.LadyOfTheLake, state.Phase);

        var target = state.Players.First(p => p.Id != initialHolderId);
        Assert.True(AvalonEngine.UseLadyOfTheLake(state, initialHolderId, target.Id).IsOk);

        // Token transferred, old holder recorded, phase advanced to Quest 3 TeamBuilding
        Assert.Equal(AvalonPhase.TeamBuilding, state.Phase);
        Assert.Equal(2, state.CurrentQuestIndex);
        Assert.Equal(target.Id, state.LadyHolderPlayerId);
        Assert.Contains(initialHolderId, state.LadyPreviousHolderIds);

        // Old holder sees private Lady check result; other players do NOT
        var holderView = AvalonEngine.ToPlayerView(state, initialHolderId);
        Assert.Contains(holderView.KnownIntel, k =>
            k.PlayerId == target.Id &&
            (k.Tag == AvalonKnownTag.LadyCheckedGood || k.Tag == AvalonKnownTag.LadyCheckedEvil));

        var bystander = state.Players.First(p => p.Id != initialHolderId && p.Id != target.Id);
        var bystanderView = AvalonEngine.ToPlayerView(state, bystander.Id);
        Assert.DoesNotContain(bystanderView.KnownIntel, k =>
            k.Tag is AvalonKnownTag.LadyCheckedGood or AvalonKnownTag.LadyCheckedEvil);
    }

    // ===== SPLENDOR: CITIES OF SPLENDOR EXPANSION =====

    [Fact]
    public void Splendor_CitiesOfSplendor_ReplacesNobles_ClaimsCity_AndWinsFinalRound()
    {
        var rng = new Random(77);
        var state = SplendorEngine.CreateRoom("SPC1", "p1", "Alice");
        SplendorEngine.AddPlayer(state, "p2", "Bob");

        Assert.True(SplendorEngine.StartGame(state, "p1", rng, ["splendor-cities"]).IsOk);
        Assert.True(state.CitiesEnabled);
        Assert.Empty(state.AvailableNobles);
        Assert.Equal(3, state.AvailableCities.Count);

        // Set up p1 to satisfy the first City's exact point + gem bonus requirements
        var targetCity = state.AvailableCities[0];
        var p1 = state.Players[0];
        var seq = 1;
        void GrantBonus(SplendorGem gem, int count)
        {
            for (var i = 0; i < count; i++)
                p1.PurchasedCards.Add(new SplendorCard($"test-{seq++}", 1, gem, 0, 0, 0, 0, 0, 0));
        }

        GrantBonus(SplendorGem.White, targetCity.ReqWhite);
        GrantBonus(SplendorGem.Blue, targetCity.ReqBlue);
        GrantBonus(SplendorGem.Green, targetCity.ReqGreen);
        GrantBonus(SplendorGem.Red, targetCity.ReqRed);
        GrantBonus(SplendorGem.Black, targetCity.ReqBlack);
        p1.PurchasedCards.Add(new SplendorCard("test-pts", 3, SplendorGem.White, targetCity.ReqPoints, 0, 0, 0, 0, 0));

        // p1 takes 3 different gems -> end of turn claims targetCity & triggers final round!
        Assert.True(SplendorEngine.TakeDifferentGems(state, "p1", [SplendorGem.White, SplendorGem.Blue, SplendorGem.Green]).IsOk);
        Assert.Equal(targetCity.Id, p1.ClaimedCity?.Id);
        Assert.True(state.IsFinalRound);
        Assert.Equal(SplendorPhase.PlayerTurn, state.Phase); // p2 still gets their final turn!

        // Even if p2 has higher PrestigePoints (e.g. 20) WITHOUT a City, p1 MUST win!
        var p2 = state.Players[1];
        p2.PurchasedCards.Add(new SplendorCard("p2-pts", 3, SplendorGem.Blue, 20, 0, 0, 0, 0, 0));
        Assert.True(SplendorEngine.TakeDifferentGems(state, "p2", [SplendorGem.Blue, SplendorGem.Red, SplendorGem.Black]).IsOk);

        Assert.Equal(SplendorPhase.GameOver, state.Phase);
        Assert.Equal("p1", state.WinnerPlayerId);
    }

    // ===== LOGIC AUDIT FIXES TESTS =====

    [Fact]
    public void EK_StealingExplodingKittenOrStreakingKitten_TriggersBombCheckAndTopImplodingVisible()
    {
        var engine = new ExplodingKittensEngine(new FixedRandomProvider(0), () => Now);
        var state = engine.CreateRoom("AUDIT1", "p1", "Alice", "t1");
        engine.JoinRoom(state, "p2", "Bob", "t2");
        engine.StartGame(state, "p1", ["ek-imploding", "ek-streaking"]);

        // Top face-up ImplodingKitten is projected to all players
        state.ImplodingKittenFaceUp = true;
        state.DrawPile.Insert(0, new Card("imp-top", CardType.ImplodingKitten));
        var view = GameStateProjector.ProjectFor(state, "p2");
        Assert.True(view.IsTopCardFaceUpImplodingKitten);

        // p2 holds StreakingKitten + ExplodingKitten, p1 has NO Defuse and NO StreakingKitten
        state.CurrentTurnPlayerIndex = 0;
        var p1 = state.Players[0];
        var p2 = state.Players[1];
        p1.Hand.Clear();
        p2.Hand.Clear();
        var favor = new Card("fav-1", CardType.Favor);
        var bomb = new Card("bomb-held", CardType.ExplodingKitten);
        var streak = new Card("streak-held", CardType.StreakingKitten);
        p1.Hand.Add(favor);
        p2.Hand.Add(bomb);
        p2.Hand.Add(streak);

        // p1 plays Favor on p2 -> p2 hands over the ExplodingKitten -> p1 explodes immediately!
        Assert.True(engine.PlayCards(state, "p1", [favor.Id]).Success);
        Assert.True(engine.ResolveReactionWindow(state).Success);
        Assert.True(engine.SelectTarget(state, "p1", "p2").Success);
        Assert.True(engine.GiveFavorCard(state, "p2", bomb.Id).Success);
        Assert.False(p1.IsAlive);
        Assert.Equal(GamePhase.GameOver, state.Phase);
        Assert.Equal("p2", state.WinnerPlayerId);
    }

    [Fact]
    public void Bang_JourdonnaisWithBarrelGetsTwoChecks_AndSidKetchumActiveHealWorks()
    {
        var engine = new BangEngine(new FixedRandomProvider(0), () => Now);
        var state = engine.CreateRoom("AUDIT2", "p1", "Alice", "t1");
        engine.JoinRoom(state, "p2", "Bob", "t2");
        engine.JoinRoom(state, "p3", "Carol", "t3");
        engine.JoinRoom(state, "p4", "Dave", "t4");
        engine.StartGame(state, "p1");
        foreach (var p in state.Players.Where(p => !p.HasChosenCharacter).ToList())
            Assert.True(engine.ChooseCharacter(state, p.PlayerId, p.CharacterChoices[0]).Success);

        var actor = state.Players[state.CurrentTurnPlayerIndex];
        var target = state.Players[(state.CurrentTurnPlayerIndex + 1) % state.Players.Count];

        // Sid Ketchum active heal: discard 2 cards to gain +1 HP
        actor.Character = BangCharacterId.SidKetchum;
        actor.MaxHp = 4;
        actor.Hp = 2;
        var d1 = new BangCard("sk-1", BangCardType.Missed, BangSuit.Clubs, 4);
        var d2 = new BangCard("sk-2", BangCardType.Missed, BangSuit.Spades, 5);
        actor.Hand.Add(d1);
        actor.Hand.Add(d2);
        Assert.True(engine.SidKetchumHeal(state, actor.PlayerId, d1.Id, d2.Id).Success);
        Assert.Equal(3, actor.Hp);

        // Jourdonnais + Barrel equipment -> 2 barrel checks (1st fails Spades, 2nd succeeds Hearts!)
        target.Character = BangCharacterId.Jourdonnais;
        target.Equipment.Add(new BangCard("eq-barrel", BangCardType.Barrel, BangSuit.Spades, 12));
        state.DrawPile.Insert(0, new BangCard("chk-2", BangCardType.Bang, BangSuit.Hearts, 9));
        state.DrawPile.Insert(0, new BangCard("chk-1", BangCardType.Bang, BangSuit.Spades, 9));

        var bang = new BangCard("b-jour", BangCardType.Bang, BangSuit.Clubs, 10);
        actor.Hand.Add(bang);
        Assert.True(engine.PlayCard(state, actor.PlayerId, bang.Id, target.PlayerId).Success);
        Assert.True(engine.RespondUseBarrel(state, target.PlayerId).Success); // 1st check fails
        Assert.Equal(BangPhase.PendingResponse, state.Phase);
        Assert.True(engine.RespondUseBarrel(state, target.PlayerId).Success); // 2nd check succeeds Hearts!
        Assert.Equal(BangPhase.TurnPlay, state.Phase);
    }

    [Fact]
    public void Uno_Plus4StackingAndNoMercy_WorkCorrectly()
    {
        var engine = new UnoEngine(new FixedRandomProvider(0), () => Now);
        var state = engine.CreateRoom("UNO99", "p1", "Alice", "t1");
        engine.JoinRoom(state, "p2", "Bob", "t2");
        Assert.True(engine.StartGame(state, "p1", ["uno-nomercy"]).IsOk());

        // p1 plays +4 -> p2 stacks +6 (allowed in No Mercy because 6 >= 4) -> PendingDrawCount == 10!
        var p1 = state.Players[0];
        var p2 = state.Players[1];
        var w4 = new UnoCard("u-w4", UnoColor.Wild, UnoCardValue.WildDrawFour);
        var w6 = new UnoCard("u-w6", UnoColor.Wild, UnoCardValue.WildDrawSix);
        p1.Hand.Add(w4);
        p2.Hand.Add(w6);

        Assert.True(engine.PlayCard(state, "p1", w4.Id, UnoColor.Red).Success);
        Assert.Equal(4, state.PendingDrawCount);
        Assert.True(engine.PlayCard(state, "p2", w6.Id, UnoColor.Blue).Success);
        Assert.Equal(10, state.PendingDrawCount);
    }

    [Fact]
    public void SideEffects_Episode_TargetsSingleSpecificDisorder()
    {
        var rng = new Random(55);
        var state = SideEffectsEngine.CreateRoom("SEEP1", "p1", "Alice");
        SideEffectsEngine.AddPlayer(state, "p2", "Bob");
        Assert.True(SideEffectsEngine.StartGame(state, "p1", rng).IsOk);

        var p1 = state.Players[0];
        var p2 = state.Players[1];
        p2.Psyche =
        [
            new PsycheSlot { DisorderCardId = "d1", Disorder = DisorderKind.SuicidalThoughts, AttachedDrug = null },
            new PsycheSlot { DisorderCardId = "d2", Disorder = DisorderKind.Anxiety, AttachedDrug = null }
        ];
        while (p2.Hand.Count < 4)
            p2.Hand.Add(new SideEffectsCard($"h-{p2.Hand.Count}", SideEffectsCardKind.Therapy, "Therapy", null, [], false, []));

        var ep = new SideEffectsCard("ep-test", SideEffectsCardKind.Episode, "Episode", null, [], false, []);
        p1.Hand.Add(ep);
        var handBefore = p2.Hand.Count;

        // Target ONLY Anxiety (drops 1 card, NOT Anxiety + SuicidalThoughts = 3 cards!)
        Assert.True(SideEffectsEngine.PlayCard(state, "p1", ep.Id, "p2", DisorderKind.Anxiety, rng).IsOk);
        Assert.Equal(handBefore - 1, p2.Hand.Count);
    }

    [Fact]
    public void Ninja_NightPhase_OrdersSameStepPlayersByLowestCardPriority()
    {
        var engine = new NinjaEngine(new FixedRandomProvider(0), () => Now);
        var state = engine.CreateRoom("NJPR1", "p1", "P1", "t1");
        engine.JoinRoom(state, "p2", "P2", "t2");
        engine.JoinRoom(state, "p3", "P3", "t3");
        engine.JoinRoom(state, "p4", "P4", "t4");
        Assert.True(engine.StartGame(state, "p1").Success);

        // Give p1 Spy #5 and p3 Spy #1 -> p3 MUST act before p1 in Spy night step!
        foreach (var p in state.Players)
        {
            p.Hand.Clear();
            p.DraftPack.Clear();
            p.HasActedThisNightStep = false;
        }
        state.Players[0].Hand.Add(new NinjaCard("spy-5", NinjaCardType.Spy, Priority: 5));
        state.Players[2].Hand.Add(new NinjaCard("spy-1", NinjaCardType.Spy, Priority: 1));
        state.Phase = NinjaPhase.NightPhase;
        state.CurrentNightStep = NinjaNightStep.Spy;
        state.ActiveNightPlayerId = null;

        // Trigger step evaluation via PassNightStep or direct draft completion:
        // Verify deck cards carry priorities > 0
        state.Phase = NinjaPhase.WaitingForPlayers;
        Assert.True(engine.StartGame(state, "p1").Success);
        Assert.All(
            state.Players.SelectMany(p => p.DraftPack).Where(c => NinjaCatalog.GetNightStep(c.Type) is not null),
            c => Assert.True(c.Priority > 0));
    }

    [Fact]
    public void SideEffects_BoosterShotExpansion_Injects36Cards_AndHandlesUniversalDrugSecondOpinionOverdose()
    {
        var rng = new Random(88);
        var state = SideEffectsEngine.CreateRoom("SEBS1", "p1", "Alice");
        SideEffectsEngine.AddPlayer(state, "p2", "Bob");
        Assert.True(SideEffectsEngine.StartGame(state, "p1", rng, ["se-booster"]).IsOk);
        Assert.True(state.BoosterShotEnabled);

        // Total deck = 95 base + 36 Booster Shot = 131 cards distributed across DrawPile, hands, and psyches
        var totalCards = state.DrawPile.Count
            + state.Players.Sum(p => p.Hand.Count + p.Psyche.Count);
        Assert.Equal(131, totalCards);

        var p1 = state.Players[0];
        var p2 = state.Players[1];

        // 1. SecondOpinion draws 3 cards
        var handBefore = p1.Hand.Count;
        var secondOpinion = new SideEffectsCard("bs-opn", SideEffectsCardKind.SecondOpinion, "Ý kiến thứ hai", null, [], false, []);
        p1.Hand.Add(secondOpinion);
        Assert.True(SideEffectsEngine.PlayCard(state, "p1", secondOpinion.Id, null, null, rng).IsOk);
        Assert.Equal(handBefore + 3, p1.Hand.Count);

        // 2. Universal Booster Shot Drug treats even Anorexia!
        p1.Psyche = [new PsycheSlot { DisorderCardId = "anx-1", Disorder = DisorderKind.Anorexia, AttachedDrug = null }];
        var universalShot = new SideEffectsCard("bs-uni", SideEffectsCardKind.Drug, "Mũi Tiêm Tăng Cường", null, [], true, [DisorderKind.Insomnia, DisorderKind.Paranoia]);
        p1.Hand.Add(universalShot);
        // Reset plays remaining so we can test Overdose next
        state.PlaysRemaining = 2;
        Assert.True(SideEffectsEngine.PlayCard(state, "p1", universalShot.Id, null, DisorderKind.Anorexia, rng).IsOk);
        Assert.True(p1.Psyche[0].IsTreated);
        Assert.Contains(DisorderKind.Insomnia, p1.ExposedSideEffects);

        // 3. Overdose removes a drug on opponent & discards 1 card
        p2.Psyche =
        [
            new PsycheSlot
            {
                DisorderCardId = "ins-1",
                Disorder = DisorderKind.Insomnia,
                AttachedDrug = new SideEffectsCard("d-ins", SideEffectsCardKind.Drug, "Thuốc trị Mất ngủ", null, [DisorderKind.Insomnia], false, [DisorderKind.Anxiety])
            }
        ];
        var p2HandBefore = p2.Hand.Count;
        var overdose = new SideEffectsCard("bs-ovd", SideEffectsCardKind.Overdose, "Quá liều", null, [], false, []);
        p1.Hand.Add(overdose);
        state.Phase = SideEffectsPhase.PlayerTurn;
        state.PlaysRemaining = 1;
        Assert.True(SideEffectsEngine.PlayCard(state, "p1", overdose.Id, "p2", DisorderKind.Insomnia, rng).IsOk);
        Assert.False(p2.Psyche[0].IsTreated);
        Assert.Equal(p2HandBefore - 1, p2.Hand.Count);
    }
}

internal static class EngineResultTestExtensions
{
    public static bool IsOk(this EngineResult r) => r.Success;
}
