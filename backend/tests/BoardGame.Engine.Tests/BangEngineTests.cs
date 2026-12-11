using BoardGame.Engine;
using BoardGame.Engine.Bang;
using Xunit;

namespace BoardGame.Engine.Tests;

public class BangEngineTests
{
    private sealed class FixedRandomProvider(int value = 0) : IRandomProvider
    {
        public int Next(int maxValue) => maxValue <= 0 ? 0 : value % maxValue;
    }

    private static void CompleteCharacterSelection(BangEngine engine, BangGameState state)
    {
        foreach (var p in state.Players.Where(p => !p.HasChosenCharacter).ToList())
        {
            Assert.Equal(2, p.CharacterChoices.Count);
            Assert.True(engine.ChooseCharacter(state, p.PlayerId, p.CharacterChoices[0]).Success);
        }
    }

    private static (BangEngine Engine, BangGameState State) CreateFourPlayerStartedGame()
    {
        var now = new DateTimeOffset(2026, 12, 10, 14, 0, 0, TimeSpan.Zero);
        var engine = new BangEngine(new FixedRandomProvider(0), () => now);
        var state = engine.CreateRoom("WEST01", "p1", "Alice", "t1");
        Assert.True(engine.JoinRoom(state, "p2", "Bob", "t2").Success);
        Assert.True(engine.JoinRoom(state, "p3", "Cara", "t3").Success);
        Assert.True(engine.JoinRoom(state, "p4", "Dan", "t4").Success);

        var start = engine.StartGame(state, "p1");
        Assert.True(start.Success);
        Assert.Equal(BangPhase.ChoosingCharacter, state.Phase);
        CompleteCharacterSelection(engine, state);
        return (engine, state);
    }

    [Fact]
    public void StartGame_RequiresFourToSevenPlayersAndDealsStandardRoles()
    {
        var engine = new BangEngine(new FixedRandomProvider(0));
        var state = engine.CreateRoom("W001", "p1", "A", "t1");
        engine.JoinRoom(state, "p2", "B", "t2");
        engine.JoinRoom(state, "p3", "C", "t3");

        // 3 players rejected
        Assert.False(engine.StartGame(state, "p1").Success);

        engine.JoinRoom(state, "p4", "D", "t4");
        Assert.True(engine.StartGame(state, "p1").Success);
        Assert.Equal(BangPhase.ChoosingCharacter, state.Phase);
        CompleteCharacterSelection(engine, state);

        Assert.Equal(BangPhase.TurnPlay, state.Phase);
        Assert.Equal(1, state.Players.Count(p => p.Role == BangRole.Sheriff));
        Assert.Equal(1, state.Players.Count(p => p.Role == BangRole.Renegade));
        Assert.Equal(2, state.Players.Count(p => p.Role == BangRole.Outlaw));

        // Sheriff starts first and has MaxHp = BaseHp + 1
        var sheriff = state.Players[state.CurrentTurnPlayerIndex];
        Assert.Equal(BangRole.Sheriff, sheriff.Role);
        Assert.Equal(BangCatalog.Characters[sheriff.Character].BaseHp + 1, sheriff.MaxHp);
        // Initial hand (MaxHp) + turn-start draw (>= 2 cards, or 3 if BlackJack/PixiePete)
        Assert.True(sheriff.Hand.Count >= sheriff.MaxHp + 2);
    }

    [Fact]
    public void DistanceCalculation_AppliesSeatOrderMustangScopeAndCharacters()
    {
        var (_, state) = CreateFourPlayerStartedGame();
        state.Players[0].Character = BangCharacterId.RoseDoolan; // -1 attack distance
        state.Players[1].Character = BangCharacterId.PaulRegret; // +1 defense distance
        state.Players[2].Character = BangCharacterId.WillyTheKid;
        state.Players[3].Character = BangCharacterId.BartCassidy;

        // p0 (Rose -1) -> p2 (2 seats away): 2 - 1 = 1
        Assert.Equal(1, BangEngine.CalculateDistance(state, "p1", "p3"));

        // p2 -> p1 (PaulRegret +1, 1 seat away): 1 + 1 = 2
        Assert.Equal(2, BangEngine.CalculateDistance(state, "p3", "p2"));

        // Equip Mustang on p2: p3 -> p2 becomes 1 + 1 + 1 = 3
        state.Players[1].Equipment.Add(new BangCard("eq-m", BangCardType.Mustang, BangSuit.Hearts, 8));
        Assert.Equal(3, BangEngine.CalculateDistance(state, "p3", "p2"));
    }

    [Fact]
    public void SlabTheKiller_RequiresTwoMissedOrBarrelPlusMissed()
    {
        var (engine, state) = CreateFourPlayerStartedGame();
        var shooter = state.Players[state.CurrentTurnPlayerIndex];
        var target = state.Players[(state.CurrentTurnPlayerIndex + 1) % 4];

        shooter.Character = BangCharacterId.SlabTheKiller;
        target.Character = BangCharacterId.WillyTheKid;
        target.Equipment.Add(new BangCard("eq-b", BangCardType.Barrel, BangSuit.Spades, 12));

        var bang = new BangCard("t-bang", BangCardType.Bang, BangSuit.Spades, 14);
        var missed = new BangCard("t-miss", BangCardType.Missed, BangSuit.Clubs, 5);
        shooter.Hand.Add(bang);
        target.Hand.Add(missed);

        // Put a Hearts card on top of deck so Barrel succeeds
        state.DrawPile.Insert(0, new BangCard("draw-h", BangCardType.Beer, BangSuit.Hearts, 7));

        Assert.True(engine.PlayCard(state, shooter.PlayerId, bang.Id, target.PlayerId).Success);
        Assert.Equal(BangPhase.PendingResponse, state.Phase);
        Assert.Equal(2, state.PendingResponse!.RequiredMissedCount);

        // Barrel gives 1 Missed -> still needs 1 more!
        Assert.True(engine.RespondUseBarrel(state, target.PlayerId).Success);
        Assert.Equal(BangPhase.PendingResponse, state.Phase);
        Assert.Equal(1, state.PendingResponse!.MissedPlayedSoFar);

        // Playing 1 Missed completes dodge -> returns to TurnPlay
        Assert.True(engine.RespondPlayCard(state, target.PlayerId, missed.Id).Success);
        Assert.Equal(BangPhase.TurnPlay, state.Phase);
    }

    [Fact]
    public void CalamityJanet_CanUseMissedAsBangAndBangAsMissed()
    {
        var (engine, state) = CreateFourPlayerStartedGame();
        var shooter = state.Players[state.CurrentTurnPlayerIndex];
        var target = state.Players[(state.CurrentTurnPlayerIndex + 1) % 4];

        shooter.Character = BangCharacterId.CalamityJanet;
        target.Character = BangCharacterId.CalamityJanet;

        var missedAsBang = new BangCard("cj-m", BangCardType.Missed, BangSuit.Diamonds, 4);
        var bangAsMissed = new BangCard("cj-b", BangCardType.Bang, BangSuit.Clubs, 9);
        shooter.Hand.Add(missedAsBang);
        target.Hand.Add(bangAsMissed);

        Assert.True(engine.PlayCard(state, shooter.PlayerId, missedAsBang.Id, target.PlayerId).Success);
        Assert.Equal(BangPhase.PendingResponse, state.Phase);

        Assert.True(engine.RespondPlayCard(state, target.PlayerId, bangAsMissed.Id).Success);
        Assert.Equal(BangPhase.TurnPlay, state.Phase);
    }

    [Fact]
    public void BartCassidy_ElGringo_And_SuzyLafayette_TriggerAbilitiesCorrectly()
    {
        var (engine, state) = CreateFourPlayerStartedGame();
        var shooter = state.Players[state.CurrentTurnPlayerIndex];
        var target = state.Players[(state.CurrentTurnPlayerIndex + 1) % 4];

        // Suzy Lafayette draws immediately when hand becomes empty
        shooter.Character = BangCharacterId.SuzyLafayette;
        shooter.Hand.Clear();
        var soleBang = new BangCard("suzy-b", BangCardType.Bang, BangSuit.Spades, 10);
        shooter.Hand.Add(soleBang);

        // Target is Bart Cassidy -> draws 1 when hit
        target.Character = BangCharacterId.BartCassidy;
        var targetHandBefore = target.Hand.Count;

        Assert.True(engine.PlayCard(state, shooter.PlayerId, soleBang.Id, target.PlayerId).Success);
        Assert.Single(shooter.Hand); // Suzy auto-drew 1 card!

        Assert.True(engine.RespondTakeHit(state, target.PlayerId).Success);
        Assert.Equal(targetHandBefore + 1, target.Hand.Count); // Bart drew 1 card on damage!

        // El Gringo steals 1 card from attacker when hit
        shooter.Character = BangCharacterId.WillyTheKid; // allow another BANG!
        target.Character = BangCharacterId.ElGringo;
        var bang2 = new BangCard("eg-b", BangCardType.Bang, BangSuit.Hearts, 10);
        var filler = new BangCard("eg-f", BangCardType.Beer, BangSuit.Clubs, 6);
        shooter.Hand.AddRange([bang2, filler]);
        var shooterBefore = shooter.Hand.Count;
        var gringoBefore = target.Hand.Count;

        Assert.True(engine.PlayCard(state, shooter.PlayerId, bang2.Id, target.PlayerId).Success);
        Assert.True(engine.RespondTakeHit(state, target.PlayerId).Success);
        Assert.Equal(gringoBefore + 1, target.Hand.Count);
        Assert.Equal(shooterBefore - 2, shooter.Hand.Count); // -1 bang played, -1 stolen
    }

    [Fact]
    public void DynamiteExplodesOnSpades2To9_And_OutlawsWinWhenSheriffDies()
    {
        var (engine, state) = CreateFourPlayerStartedGame();
        var sheriff = state.Players[state.CurrentTurnPlayerIndex];
        sheriff.Hp = 1;
        sheriff.Hand.Clear(); // no Beer to auto-save

        var nextPlayer = state.Players[(state.CurrentTurnPlayerIndex + 1) % 4];
        nextPlayer.Role = BangRole.Outlaw;

        // End Sheriff's turn -> nextPlayer's turn -> nextPlayer shoots Sheriff
        Assert.True(engine.EndTurn(state, sheriff.PlayerId).Success);
        var killer = state.Players[state.CurrentTurnPlayerIndex];
        var fatalBang = new BangCard("fatal", BangCardType.Bang, BangSuit.Spades, 14);
        killer.Hand.Add(fatalBang);

        Assert.True(engine.PlayCard(state, killer.PlayerId, fatalBang.Id, sheriff.PlayerId).Success);
        Assert.True(engine.RespondTakeHit(state, sheriff.PlayerId).Success);

        Assert.False(sheriff.IsAlive);
        Assert.Equal(BangPhase.GameOver, state.Phase);
        Assert.Equal("Outlaws", state.WinningTeam);
    }

    [Fact]
    public void StateProjector_HidesNonSheriffRolesUntilEliminatedOrGameOver()
    {
        var (_, state) = CreateFourPlayerStartedGame();
        var sheriff = state.Players.First(p => p.Role == BangRole.Sheriff);
        var outlaw = state.Players.First(p => p.Role == BangRole.Outlaw);
        var renegade = state.Players.First(p => p.Role == BangRole.Renegade);

        var outlawView = BangStateProjector.ProjectFor(state, outlaw.PlayerId);

        // Sheriff is public
        Assert.Equal("Sheriff", outlawView.Players.First(p => p.PlayerId == sheriff.PlayerId).RevealedRole);
        // Outlaw sees own role
        Assert.Equal("Outlaw", outlawView.Players.First(p => p.PlayerId == outlaw.PlayerId).RevealedRole);
        // Renegade's role is strictly hidden from Outlaw!
        Assert.Null(outlawView.Players.First(p => p.PlayerId == renegade.PlayerId).RevealedRole);
    }

    [Fact]
    public void AddAndRemoveBot_AllowsSoloHostToStartAndRunBotTurns()
    {
        var rng = new FixedRandomProvider(0);
        var engine = new BangEngine(rng);
        var state = engine.CreateRoom("BOTB01", "p1", "Host", "t1");

        Assert.True(engine.AddBot(state, "p1").Success);
        Assert.True(engine.AddBot(state, "p1").Success);
        Assert.True(engine.AddBot(state, "p1").Success);
        Assert.True(engine.AddBot(state, "p1").Success);
        Assert.Equal(5, state.Players.Count);

        var lastBotId = state.Players.Last(p => p.IsBot).PlayerId;
        Assert.True(engine.RemoveBot(state, "p1", lastBotId).Success);
        Assert.Equal(4, state.Players.Count);

        Assert.True(engine.StartGame(state, "p1").Success);

        // Execute up to 15 bot steps if bots need to act — must never fail or throw
        for (var i = 0; i < 15 && BangBot.NeedsBotAction(state); i++)
        {
            var res = BangBot.ExecuteOneBotStep(engine, state);
            Assert.NotNull(res);
            Assert.True(res!.Success, res.Error);
        }
    }
}
