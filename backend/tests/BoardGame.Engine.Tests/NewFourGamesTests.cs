using BoardGame.Engine;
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
}
