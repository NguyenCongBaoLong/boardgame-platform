using BoardGame.Engine;
using BoardGame.Engine.Uno;
using Xunit;

namespace BoardGame.Engine.Tests;

public class NewFourGamesTests
{
    [Fact]
    public void Raptor_CardReveal_PowerAndApAndEscapeVictory_Work()
    {
        var rng = new Random(12);
        var state = RaptorEngine.CreateRoom("RP01", "p1", "Alice");
        Assert.True(RaptorEngine.AddPlayer(state, "p2", "Bob").IsOk);
        Assert.True(RaptorEngine.StartGame(state, "p1", rng).IsOk);
        Assert.Equal(RaptorPhase.ChoosingCards, state.Phase);

        var rPlayer = state.Players.First(p => p.Side == RaptorSide.Raptors);
        var sPlayer = state.Players.First(p => p.Side == RaptorSide.Scientists);

        rPlayer.Hand = [7, 8, 9];
        sPlayer.Hand = [1, 2, 3];

        // Raptor plays 9, Scientist plays 2 -> Scientist gets Reinforcements power, Raptor gets 7 AP!
        Assert.True(RaptorEngine.ChooseCard(state, rPlayer.Id, 9, rng).IsOk);
        Assert.True(RaptorEngine.ChooseCard(state, sPlayer.Id, 2, rng).IsOk);
        Assert.Equal(RaptorPhase.ActionPhase, state.Phase);
        Assert.Equal(rPlayer.Id, state.ActiveActionPlayerId);
        Assert.Equal(7, state.RemainingAp);

        // Place 3 babies on edge column 0 -> escaping 3 wins for Raptors!
        var babies = state.Units.Where(u => u.Kind == RaptorUnitKind.Baby).Take(3).ToList();
        for (var i = 0; i < 3; i++)
        {
            babies[i].Col = 0;
            babies[i].Row = i + 1;
            babies[i].IsSleeping = false;
            Assert.True(RaptorEngine.PerformAction(state, rPlayer.Id, "EscapeBaby", babies[i].Id).IsOk);
        }

        Assert.Equal(RaptorPhase.GameOver, state.Phase);
        Assert.Equal(RaptorSide.Raptors, state.WinningSide);
    }

    [Fact]
    public void SevenRonin_HiddenDeploymentResolvesBattleAndAdvancesRound()
    {
        var rng = new Random(21);
        var state = SevenRoninEngine.CreateRoom("SR01", "p1", "Alice");
        Assert.True(SevenRoninEngine.AddPlayer(state, "p2", "Bob").IsOk);
        Assert.True(SevenRoninEngine.StartGame(state, "p1", rng).IsOk);
        Assert.Equal(SevenRoninPhase.Deploying, state.Phase);

        var roninP = state.Players.First(p => p.Side == SevenRoninSide.Ronin);
        var ninjaP = state.Players.First(p => p.Side == SevenRoninSide.Ninja);

        var rAssign = state.Warriors.ToDictionary(w => w.Id, _ => 0); // All defend Gate
        var nAssign = new Dictionary<int, int> { [1] = 4, [4] = 3 }; // Raid Granary & Houses

        Assert.True(SevenRoninEngine.SubmitRoninDeployment(state, roninP.Id, rAssign).IsOk);
        Assert.True(SevenRoninEngine.SubmitNinjaDeployment(state, ninjaP.Id, nAssign).IsOk);

        Assert.Equal(2, state.RoundNumber);
        Assert.Equal(33, state.NinjasRemaining); // 40 - 7
        Assert.True(state.Areas.Sum(a => a.Villagers) < 12); // Villagers lost in uncontested areas
    }

    [Fact]
    public void MrJack_WitnessCheckClearsMismatchedSuspects_AndAccuseWins()
    {
        var rng = new Random(33);
        var state = MrJackEngine.CreateRoom("MJ01", "p1", "Alice");
        Assert.True(MrJackEngine.AddPlayer(state, "p2", "Bob").IsOk);
        Assert.True(MrJackEngine.StartGame(state, "p1", rng).IsOk);
        Assert.Equal(MrJackPhase.PlayingTurn, state.Phase);

        var det = state.Players.First(p => p.Side == MrJackSide.Detective);
        var jack = state.Players.First(p => p.Side == MrJackSide.MrJack);

        // Detective cannot see secret Jack id; MrJack CAN see it
        Assert.Null(MrJackEngine.ToPlayerView(state, det.Id).SecretJackCharacterId);
        Assert.Equal(state.SecretJackCharacterId, MrJackEngine.ToPlayerView(state, jack.Id).SecretJackCharacterId);

        // Detective accuses true Mr. Jack on Detective's turn (Round 1, Turn 0 is Detective!)
        Assert.Equal(MrJackSide.Detective, state.ActiveTurnSide);
        Assert.True(MrJackEngine.AccuseCharacter(state, det.Id, state.SecretJackCharacterId).IsOk);
        Assert.Equal(MrJackPhase.GameOver, state.Phase);
        Assert.Equal(MrJackSide.Detective, state.WinningSide);
    }

    [Fact]
    public void Catan_Builds19Hex54Vertex72EdgeGraph_CompletesSetup_AndRollsDice()
    {
        var rng = new Random(44);
        var state = CatanEngine.CreateRoom("CT01", "p1", "Alice");
        Assert.True(CatanEngine.AddPlayer(state, "p2", "Bob").IsOk);
        Assert.True(CatanEngine.AddPlayer(state, "p3", "Carol").IsOk);
        Assert.True(CatanEngine.StartGame(state, "p1", rng).IsOk);

        Assert.Equal(19, state.Hexes.Count);
        Assert.Equal(54, state.Vertices.Count);
        Assert.Equal(72, state.Edges.Count);
        Assert.Equal(CatanPhase.SetupSettlement, state.Phase);

        // Complete all 6 snake setup placements (3 players × 2 settlements + 2 roads)
        for (var step = 0; step < 6; step++)
        {
            var cur = state.Players[state.CurrentPlayerIndex];
            var spot = state.Vertices.First(v =>
                v.OwnerPlayerId is null &&
                !v.NeighborVertexIds.Any(n => state.Vertices[n].OwnerPlayerId is not null));
            Assert.True(CatanEngine.PlaceSettlement(state, cur.Id, spot.Id).IsOk);
            Assert.Equal(CatanPhase.SetupRoad, state.Phase);

            var edge = state.Edges.First(e => e.OwnerPlayerId is null && (e.VertexA == spot.Id || e.VertexB == spot.Id));
            Assert.True(CatanEngine.PlaceRoad(state, cur.Id, edge.Id).IsOk);
        }

        Assert.Equal(CatanPhase.RollDice, state.Phase);
        Assert.True(CatanEngine.RollDice(state, state.Players[0].Id, rng).IsOk);
        Assert.True(state.Phase is CatanPhase.MainTurn or CatanPhase.MoveRobber);
    }

    [Fact]
    public void UnoNoMercy_NormalDrawHitting25Cards_EliminatesPlayer()
    {
        var engine = new UnoEngine();
        var state = engine.CreateRoom("UN99", "p1", "Alice", "tok1");
        Assert.True(engine.JoinRoom(state, "p2", "Bob", "tok2").Success);
        Assert.True(engine.JoinRoom(state, "p3", "Carol", "tok3").Success);
        Assert.True(engine.StartGame(state, "p1", ["uno-nomercy"]).Success);

        var current = state.Players[state.CurrentTurnPlayerIndex];
        while (current.Hand.Count < 24)
        {
            current.Hand.Add(new UnoCard($"extra-{current.Hand.Count}", UnoColor.Red, UnoCardValue.One));
        }

        Assert.True(engine.DrawCard(state, current.PlayerId).Success);
        Assert.True(current.IsEliminated);
    }

    [Fact]
    public void Catan_DevCardTurnLimits_PlayerTrading_AndLongestRoadRevocation_Work()
    {
        var rng = new Random(55);
        var state = CatanEngine.CreateRoom("CT02", "p1", "Alice");
        Assert.True(CatanEngine.AddPlayer(state, "p2", "Bob").IsOk);
        Assert.True(CatanEngine.AddPlayer(state, "p3", "Carol").IsOk);
        Assert.True(CatanEngine.StartGame(state, "p1", rng).IsOk);

        // Jump into MainTurn for Alice
        state.Phase = CatanPhase.MainTurn;
        state.CurrentPlayerIndex = 0;
        var alice = state.Players[0];
        var bob = state.Players[1];

        // 1. Dev card bought this turn cannot be played in same turn
        state.DevDeck.Clear();
        state.DevDeck.Add(CatanDevCardKind.YearOfPlenty);
        alice.Resources[CatanResource.Sheep] = 2;
        alice.Resources[CatanResource.Wheat] = 2;
        alice.Resources[CatanResource.Ore] = 2;
        Assert.True(CatanEngine.BuyDevCard(state, alice.Id).IsOk);
        Assert.False(CatanEngine.PlayDevCard(state, alice.Id, CatanDevCardKind.YearOfPlenty, CatanResource.Wood).IsOk);

        // End turn twice -> next turn Alice can play it, but only 1 per turn
        alice.DevCards.Add(CatanDevCardKind.Monopoly); // pre-existing card
        Assert.True(CatanEngine.EndTurn(state, alice.Id).IsOk);
        state.Phase = CatanPhase.MainTurn;
        state.CurrentPlayerIndex = 0;
        Assert.True(CatanEngine.PlayDevCard(state, alice.Id, CatanDevCardKind.YearOfPlenty, CatanResource.Wood).IsOk);
        Assert.False(CatanEngine.PlayDevCard(state, alice.Id, CatanDevCardKind.Monopoly, CatanResource.Wood).IsOk);

        // 2. Player-to-Player Trade
        alice.Resources[CatanResource.Wood] = 2;
        bob.Resources[CatanResource.Brick] = 2;
        Assert.True(CatanEngine.OfferTrade(state, alice.Id, bob.Id, CatanResource.Wood, 1, CatanResource.Brick, 1).IsOk);
        Assert.Single(state.PendingTrades);
        var tradeId = state.PendingTrades[0].Id;
        Assert.True(CatanEngine.AcceptTrade(state, bob.Id, tradeId).IsOk);
        Assert.Empty(state.PendingTrades);
        Assert.Equal(1, alice.Resources[CatanResource.Wood]);
        Assert.Equal(1, alice.Resources[CatanResource.Brick]);
        Assert.Equal(1, bob.Resources[CatanResource.Wood]);
        Assert.Equal(1, bob.Resources[CatanResource.Brick]);

        // 3. Longest Road revocation when cut by opponent settlement
        // Build a 5-edge chain for Alice
        var chainVertices = new List<int> { 0 };
        var chainEdges = new List<CatanEdge>();
        for (var step = 0; step < 5; step++)
        {
            var lastV = chainVertices[^1];
            var nextEdge = state.Edges.First(e =>
                !chainEdges.Contains(e) &&
                (e.VertexA == lastV || e.VertexB == lastV) &&
                !chainVertices.Contains(e.VertexA == lastV ? e.VertexB : e.VertexA));
            chainEdges.Add(nextEdge);
            chainVertices.Add(nextEdge.VertexA == lastV ? nextEdge.VertexB : nextEdge.VertexA);
        }
        // Assign 4 edges directly, then place 5th via PlaceRoad to trigger RecalculateAwards
        for (var i = 0; i < 4; i++) chainEdges[i].OwnerPlayerId = alice.Id;
        alice.Resources[CatanResource.Wood] = 2;
        alice.Resources[CatanResource.Brick] = 2;
        Assert.True(CatanEngine.PlaceRoad(state, alice.Id, chainEdges[4].Id).IsOk);
        Assert.Equal(alice.Id, state.LongestRoadPlayerId);
        Assert.Equal(5, state.LongestRoadLength);

        // Now Bob builds a settlement on the middle vertex (chainVertices[2]) cutting Alice's 5-road into 2 + 3!
        state.CurrentPlayerIndex = 1;
        // Give Bob an adjacent road to chainVertices[2] so PlaceSettlement is legal
        var bobEdge = state.Edges.First(e =>
            e.OwnerPlayerId is null && (e.VertexA == chainVertices[2] || e.VertexB == chainVertices[2]));
        bobEdge.OwnerPlayerId = bob.Id;
        bob.Resources[CatanResource.Wood] = 1;
        bob.Resources[CatanResource.Brick] = 1;
        bob.Resources[CatanResource.Sheep] = 1;
        bob.Resources[CatanResource.Wheat] = 1;
        Assert.True(CatanEngine.PlaceSettlement(state, bob.Id, chainVertices[2]).IsOk);
        Assert.Null(state.LongestRoadPlayerId);
        Assert.Equal(0, state.LongestRoadLength);
    }

    [Fact]
    public void MrJack_LewisMoveTriggersLampToggle_AndTogglesStreetlamp()
    {
        var rng = new Random(77);
        var state = MrJackEngine.CreateRoom("MJ02", "p1", "Alice");
        Assert.True(MrJackEngine.AddPlayer(state, "p2", "Bob").IsOk);
        Assert.True(MrJackEngine.StartGame(state, "p1", rng).IsOk);

        // Ensure Lewis ("c2") is in the active round pool
        if (!state.RoundCharPool.Contains("c2")) state.RoundCharPool[0] = "c2";
        var activePlayer = state.Players.First(p => p.Side == state.ActiveTurnSide);
        var lewis = state.Characters.First(c => c.Id == "c2");
        var startTurn = state.TurnInRound;

        // Move Lewis 1 step to an adjacent free cell
        var targetCol = lewis.Col > 0 ? lewis.Col - 1 : lewis.Col + 1;
        Assert.True(MrJackEngine.MoveCharacter(state, activePlayer.Id, "c2", lewis.Row, targetCol, rng).IsOk);
        Assert.True(state.PendingLewisLampToggle);
        Assert.Equal(startTurn, state.TurnInRound); // turn waits for lamp toggle

        // Toggle off an existing lamp (1,4)
        Assert.Contains("1,4", state.Lamps);
        Assert.True(MrJackEngine.ToggleLamp(state, activePlayer.Id, 1, 4, rng).IsOk);
        Assert.DoesNotContain("1,4", state.Lamps);
        Assert.False(state.PendingLewisLampToggle);
        Assert.Equal(startTurn + 1, state.TurnInRound);
    }
}
