using BoardGame.Engine;
using BoardGame.Engine.Cards;
using BoardGame.Engine.Models;
using BoardGame.Engine.Projection;
using Xunit;

namespace BoardGame.Engine.Tests;

public class ExplodingKittensEngineTests
{
    private sealed class FixedRandomProvider(int value = 0) : IRandomProvider
    {
        public int Next(int maxValue) => maxValue <= 0 ? 0 : value % maxValue;
    }

    private static (ExplodingKittensEngine Engine, GameState State) CreateTwoPlayerStartedGame()
    {
        var now = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var engine = new ExplodingKittensEngine(new FixedRandomProvider(0), () => now);
        var state = engine.CreateRoom("ABC123", "p1", "Alice", "tok-1");
        var join = engine.JoinRoom(state, "p2", "Bob", "tok-2");
        Assert.True(join.Success);

        var start = engine.StartGame(state, "p1");
        Assert.True(start.Success);
        return (engine, state);
    }

    [Fact]
    public void StartGame_DealsEightCardsIncludingOneDefuseAndCorrectBombs()
    {
        var (_, state) = CreateTwoPlayerStartedGame();

        Assert.Equal(GamePhase.TurnActionWindow, state.Phase);
        Assert.All(state.Players, p =>
        {
            Assert.Equal(8, p.Hand.Count);
            Assert.Contains(p.Hand, c => c.Type == CardType.Defuse);
        });

        var bombCount = state.DrawPile.Count(c => c.Type == CardType.ExplodingKitten);
        Assert.Equal(state.Players.Count - 1, bombCount);
    }

    [Fact]
    public void Skip_EndsTurnWithoutDrawing()
    {
        var (engine, state) = CreateTwoPlayerStartedGame();
        var skipCard = new Card("test-skip", CardType.Skip);
        state.Players[0].Hand.Add(skipCard);
        var initialDeckCount = state.DrawPile.Count;

        var play = engine.PlayCards(state, "p1", [skipCard.Id]);
        Assert.True(play.Success);
        Assert.Equal(GamePhase.ReactionWindowNope, state.Phase);

        var resolve = engine.ResolveReactionWindow(state);
        Assert.True(resolve.Success);
        Assert.Equal(GamePhase.TurnActionWindow, state.Phase);
        Assert.Equal(1, state.CurrentTurnPlayerIndex); // Bob's turn
        Assert.Equal(initialDeckCount, state.DrawPile.Count);
    }

    [Fact]
    public void Attack_StacksTurnsWhenChained()
    {
        var (engine, state) = CreateTwoPlayerStartedGame();
        var atk1 = new Card("atk-1", CardType.Attack);
        var atk2 = new Card("atk-2", CardType.Attack);
        state.Players[0].Hand.Add(atk1);
        state.Players[1].Hand.Add(atk2);

        // Alice plays Attack -> Bob gets 2 turns
        Assert.True(engine.PlayCards(state, "p1", [atk1.Id]).Success);
        Assert.True(engine.ResolveReactionWindow(state).Success);
        Assert.Equal(1, state.CurrentTurnPlayerIndex);
        Assert.Equal(2, state.RemainingDrawsForCurrentTurn);

        // Bob chains Attack -> Alice gets 4 turns
        Assert.True(engine.PlayCards(state, "p2", [atk2.Id]).Success);
        Assert.True(engine.ResolveReactionWindow(state).Success);
        Assert.Equal(0, state.CurrentTurnPlayerIndex);
        Assert.Equal(4, state.RemainingDrawsForCurrentTurn);
    }

    [Fact]
    public void NopeChain_OddCancelsAction_EvenRestoresAction()
    {
        var (engine, state) = CreateTwoPlayerStartedGame();
        var skip1 = new Card("skip-1", CardType.Skip);
        var nope1 = new Card("nope-1", CardType.Nope);
        state.Players[0].Hand.Add(skip1);
        state.Players[1].Hand.Add(nope1);

        // Odd Nope cancels Skip -> remains Alice's turn
        Assert.True(engine.PlayCards(state, "p1", [skip1.Id]).Success);
        Assert.True(engine.PlayNope(state, "p2", nope1.Id).Success);
        Assert.True(engine.ResolveReactionWindow(state).Success);
        Assert.Equal(0, state.CurrentTurnPlayerIndex);
        Assert.Equal(GamePhase.TurnActionWindow, state.Phase);

        // Even Nope (Yup) restores Skip -> advances to Bob's turn
        var skip2 = new Card("skip-2", CardType.Skip);
        var nope2 = new Card("nope-2", CardType.Nope);
        var nope3 = new Card("nope-3", CardType.Nope);
        state.Players[0].Hand.Add(skip2);
        state.Players[1].Hand.Add(nope2);
        state.Players[0].Hand.Add(nope3);

        Assert.True(engine.PlayCards(state, "p1", [skip2.Id]).Success);
        Assert.True(engine.PlayNope(state, "p2", nope2.Id).Success);
        Assert.True(engine.PlayNope(state, "p1", nope3.Id).Success);
        Assert.Equal(2, state.PendingAction!.NopeCount);

        // Only Bob needs to pass now (Alice just played the latest Nope) -> auto-resolves
        Assert.True(engine.PassNope(state, "p2").Success);
        Assert.Equal(GamePhase.TurnActionWindow, state.Phase);
        Assert.Equal(1, state.CurrentTurnPlayerIndex);
    }

    [Fact]
    public void NopeWindow_ExcludesLastActorFromSelfNopingOrPassing()
    {
        var (engine, state) = CreateTwoPlayerStartedGame();
        var skip = new Card("skip-self", CardType.Skip);
        var aliceNope = new Card("alice-nope", CardType.Nope);
        var bobNope = new Card("bob-nope", CardType.Nope);
        state.Players[0].Hand.AddRange([skip, aliceNope]);
        state.Players[1].Hand.Add(bobNope);

        Assert.True(engine.PlayCards(state, "p1", [skip.Id]).Success);

        // Projection: Alice cannot react to her own card; Bob can
        var aliceView = GameStateProjector.ProjectFor(state, "p1");
        var bobView = GameStateProjector.ProjectFor(state, "p2");
        Assert.False(aliceView.PendingAction!.CanViewerReactNope);
        Assert.True(bobView.PendingAction!.CanViewerReactNope);

        // Alice cannot self-Nope or PassNope on her own card
        Assert.False(engine.PlayNope(state, "p1", aliceNope.Id).Success);
        Assert.False(engine.PassNope(state, "p1").Success);

        // Bob Nopes -> now Alice CAN counter-Nope, while Bob cannot self-Nope
        Assert.True(engine.PlayNope(state, "p2", bobNope.Id).Success);
        Assert.True(GameStateProjector.ProjectFor(state, "p1").PendingAction!.CanViewerReactNope);
        Assert.False(GameStateProjector.ProjectFor(state, "p2").PendingAction!.CanViewerReactNope);

        // If Alice passes on Bob's Nope, action is immediately canceled without asking Bob
        Assert.True(engine.PassNope(state, "p1").Success);
        Assert.Equal(GamePhase.TurnActionWindow, state.Phase);
        Assert.Equal(0, state.CurrentTurnPlayerIndex);
    }

    [Fact]
    public void SeeTheFuture_OnlyRevealsTopThreeCardsToCasterInProjection()
    {
        var (engine, state) = CreateTwoPlayerStartedGame();
        var stf = new Card("stf-1", CardType.SeeTheFuture);
        state.Players[0].Hand.Add(stf);
        var expectedTop3 = state.DrawPile.Take(3).ToList();

        Assert.True(engine.PlayCards(state, "p1", [stf.Id]).Success);
        Assert.True(engine.ResolveReactionWindow(state).Success);

        var aliceView = GameStateProjector.ProjectFor(state, "p1");
        var bobView = GameStateProjector.ProjectFor(state, "p2");

        Assert.NotNull(aliceView.PeekCards);
        Assert.Equal(expectedTop3, aliceView.PeekCards);
        Assert.Null(bobView.PeekCards);
    }

    [Fact]
    public void Favor_RequiresTargetSelectionThenTargetChoosesCardToGive()
    {
        var (engine, state) = CreateTwoPlayerStartedGame();
        var favor = new Card("favor-1", CardType.Favor);
        var bobGift = new Card("bob-gift", CardType.TacoCat);
        state.Players[0].Hand.Add(favor);
        state.Players[1].Hand.Add(bobGift);

        Assert.True(engine.PlayCards(state, "p1", [favor.Id]).Success);
        Assert.True(engine.ResolveReactionWindow(state).Success);
        Assert.Equal(GamePhase.PendingChoiceTarget, state.Phase);
        Assert.True(state.PendingAction!.IsWaitingForTargetSelection);

        Assert.True(engine.SelectTarget(state, "p1", "p2").Success);
        Assert.Equal(GamePhase.PendingChoiceTarget, state.Phase);
        Assert.True(state.PendingAction!.IsWaitingForFavorCard);

        Assert.True(engine.GiveFavorCard(state, "p2", bobGift.Id).Success);
        Assert.Equal(GamePhase.TurnActionWindow, state.Phase);
        Assert.Contains(state.Players[0].Hand, c => c.Id == bobGift.Id);
        Assert.DoesNotContain(state.Players[1].Hand, c => c.Id == bobGift.Id);
    }

    [Fact]
    public void TwoOfAKindCatCombo_StealsRandomCardFromTarget()
    {
        var (engine, state) = CreateTwoPlayerStartedGame();
        var cat1 = new Card("cat-1", CardType.TacoCat);
        var cat2 = new Card("cat-2", CardType.TacoCat);
        var wrongCat = new Card("cat-3", CardType.BeardCat);
        state.Players[0].Hand.AddRange([cat1, cat2, wrongCat]);

        // Mismatched cats rejected
        Assert.False(engine.PlayCards(state, "p1", [cat1.Id, wrongCat.Id]).Success);

        var bobBeforeCount = state.Players[1].Hand.Count;
        var aliceBeforeCount = state.Players[0].Hand.Count;

        Assert.True(engine.PlayCards(state, "p1", [cat1.Id, cat2.Id], targetPlayerId: "p2").Success);
        Assert.True(engine.ResolveReactionWindow(state).Success);

        Assert.Equal(GamePhase.TurnActionWindow, state.Phase);
        Assert.Equal(bobBeforeCount - 1, state.Players[1].Hand.Count);
        // Alice spent 2 cats and gained 1 stolen card -> net -1
        Assert.Equal(aliceBeforeCount - 1, state.Players[0].Hand.Count);
    }

    [Fact]
    public void ThreeOfAKindCombo_StealsNamedCardOnHitAndMissesGracefully()
    {
        var (engine, state) = CreateTwoPlayerStartedGame();
        var c1 = new Card("3k-1", CardType.TacoCat);
        var c2 = new Card("3k-2", CardType.TacoCat);
        var c3 = new Card("3k-3", CardType.TacoCat);
        state.Players[0].Hand.AddRange([c1, c2, c3]);

        var bobDefuse = state.Players[1].Hand.First(c => c.Type == CardType.Defuse);

        Assert.True(engine.PlayCards(state, "p1", [c1.Id, c2.Id, c3.Id]).Success);
        Assert.True(engine.ResolveReactionWindow(state).Success);
        Assert.Equal(GamePhase.PendingChoiceTarget, state.Phase);
        Assert.True(state.PendingAction!.IsWaitingForThreeOfAKindChoice);

        Assert.True(engine.ResolveThreeOfAKind(state, "p1", "p2", CardType.Defuse).Success);
        Assert.Equal(GamePhase.TurnActionWindow, state.Phase);
        Assert.Contains(state.Players[0].Hand, c => c.Id == bobDefuse.Id);
        Assert.DoesNotContain(state.Players[1].Hand, c => c.Id == bobDefuse.Id);

        // Miss case: Bob no longer has any Defuse
        var s1 = new Card("3m-1", CardType.Skip);
        var s2 = new Card("3m-2", CardType.Skip);
        var s3 = new Card("3m-3", CardType.Skip);
        state.Players[0].Hand.AddRange([s1, s2, s3]);
        var aliceCountBefore = state.Players[0].Hand.Count;

        Assert.True(engine.PlayCards(state, "p1", [s1.Id, s2.Id, s3.Id]).Success);
        Assert.True(engine.ResolveReactionWindow(state).Success);
        Assert.True(engine.ResolveThreeOfAKind(state, "p1", "p2", CardType.Defuse).Success);
        Assert.Equal(GamePhase.TurnActionWindow, state.Phase);
        Assert.Equal(aliceCountBefore - 3, state.Players[0].Hand.Count);
    }

    [Fact]
    public void FiveDifferentCombo_PicksEligibleCardFromDiscardPile()
    {
        var (engine, state) = CreateTwoPlayerStartedGame();
        var discardedDefuse = new Card("disc-defuse", CardType.Defuse);
        var discardedBomb = new Card("disc-bomb", CardType.ExplodingKitten);
        state.DiscardPile.AddRange([discardedDefuse, discardedBomb]);

        var d1 = new Card("5d-1", CardType.TacoCat);
        var d2 = new Card("5d-2", CardType.BeardCat);
        var d3 = new Card("5d-3", CardType.Skip);
        var d4 = new Card("5d-4", CardType.Shuffle);
        var d5 = new Card("5d-5", CardType.Favor);
        state.Players[0].Hand.AddRange([d1, d2, d3, d4, d5]);

        Assert.True(engine.PlayCards(state, "p1", [d1.Id, d2.Id, d3.Id, d4.Id, d5.Id]).Success);
        Assert.True(engine.ResolveReactionWindow(state).Success);
        Assert.Equal(GamePhase.PendingChoiceTarget, state.Phase);
        Assert.True(state.PendingAction!.IsWaitingForDiscardPick);

        var aliceView = GameStateProjector.ProjectFor(state, "p1");
        Assert.NotNull(aliceView.SelectableDiscardCards);
        Assert.Single(aliceView.SelectableDiscardCards);
        Assert.Equal(discardedDefuse.Id, aliceView.SelectableDiscardCards[0].Id);

        // Cannot pick own played card or bomb
        Assert.False(engine.PickDiscardCard(state, "p1", d1.Id).Success);
        Assert.False(engine.PickDiscardCard(state, "p1", discardedBomb.Id).Success);

        // Picking eligible Defuse succeeds
        Assert.True(engine.PickDiscardCard(state, "p1", discardedDefuse.Id).Success);
        Assert.Equal(GamePhase.TurnActionWindow, state.Phase);
        Assert.Contains(state.Players[0].Hand, c => c.Id == discardedDefuse.Id);
        Assert.DoesNotContain(state.DiscardPile, c => c.Id == discardedDefuse.Id);
    }

    [Fact]
    public void DrawingExplodingKitten_WithDefuse_ReinsertsAtChosenIndex()
    {
        var (engine, state) = CreateTwoPlayerStartedGame();
        var bomb = new Card("top-bomb", CardType.ExplodingKitten);
        state.DrawPile.Insert(0, bomb);

        var draw = engine.DrawCard(state, "p1");
        Assert.True(draw.Success);
        Assert.Equal(GamePhase.PendingChoiceDefuse, state.Phase);
        Assert.Equal("p1", state.DefusingPlayerId);

        var reinsert = engine.ReinsertExplodingKitten(state, "p1", 0);
        Assert.True(reinsert.Success);
        Assert.Equal(GamePhase.TurnActionWindow, state.Phase);
        Assert.Equal(bomb.Id, state.DrawPile[0].Id);
        Assert.Equal(1, state.CurrentTurnPlayerIndex); // Turn advanced to Bob
    }

    [Fact]
    public void DrawingExplodingKitten_WithoutDefuse_EliminatesPlayerAndEndsGame()
    {
        var (engine, state) = CreateTwoPlayerStartedGame();
        state.Players[0].Hand.RemoveAll(c => c.Type == CardType.Defuse);
        var bomb = new Card("fatal-bomb", CardType.ExplodingKitten);
        state.DrawPile.Insert(0, bomb);

        var draw = engine.DrawCard(state, "p1");
        Assert.True(draw.Success);
        Assert.False(state.Players[0].IsAlive);
        Assert.Equal(GamePhase.GameOver, state.Phase);
        Assert.Equal("p2", state.WinnerPlayerId);

        // Host can restart game back to WaitingForPlayers
        var restart = engine.RestartGame(state, "p1");
        Assert.True(restart.Success);
        Assert.Equal(GamePhase.WaitingForPlayers, state.Phase);
        Assert.All(state.Players, p => Assert.True(p.IsAlive));
    }

    [Fact]
    public void Projector_NeverExposesOpponentsHandOrDeckOrder()
    {
        var (_, state) = CreateTwoPlayerStartedGame();
        var bobView = GameStateProjector.ProjectFor(state, "p2");

        Assert.Equal(state.Players[1].Hand.Count, bobView.MyHand.Count);
        Assert.All(state.Players[0].Hand, aliceCard =>
            Assert.DoesNotContain(bobView.MyHand, c => c.Id == aliceCard.Id));
        Assert.Equal(state.DrawPile.Count, bobView.DrawPileCount);
    }

    [Fact]
    public void AddAndRemoveBot_AllowsSoloHostToPlayExplodingKittensWithBots()
    {
        var rng = new FixedRandomProvider(0);
        var engine = new ExplodingKittensEngine(rng);
        var state = engine.CreateRoom("BOTEK1", "p1", "Host", "t1");

        Assert.True(engine.AddBot(state, "p1").Success);
        Assert.True(engine.AddBot(state, "p1").Success);
        Assert.Equal(3, state.Players.Count);

        var botId = state.Players.Last(p => p.IsBot).PlayerId;
        Assert.True(engine.RemoveBot(state, "p1", botId).Success);
        Assert.Equal(2, state.Players.Count);

        Assert.True(engine.StartGame(state, "p1").Success);
        // Host draws a safe card (or bomb) -> turn moves to bot
        state.DrawPile.Insert(0, new Card("safe-1", CardType.TacoCat));
        Assert.True(engine.DrawCard(state, "p1").Success);
        Assert.True(ExplodingKittensBot.NeedsBotAction(state));

        var step = ExplodingKittensBot.ExecuteOneBotStep(engine, state, rng);
        Assert.NotNull(step);
        Assert.True(step!.Success, step.Error);
    }
}
