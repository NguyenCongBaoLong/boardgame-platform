using BoardGame.Engine;
using Xunit;

namespace BoardGame.Engine.Tests;

public class WerewolfEngineTests
{
    private static WerewolfRoomState CreateRoom(int count)
    {
        var state = WerewolfEngine.CreateRoom("WW001", "p1", "Alice");
        for (var i = 2; i <= count; i++)
            Assert.True(WerewolfEngine.AddPlayer(state, $"p{i}", $"Player{i}").IsOk);
        return state;
    }

    [Fact]
    public void CustomRoles_ValidatedAndHiddenFromOtherPlayersUntilGameOver()
    {
        var state = CreateRoom(5);

        // Wrong count rejected
        Assert.False(WerewolfEngine.StartGame(state, "p1", [WerewolfRole.Werewolf, WerewolfRole.Seer]).IsOk);
        // Zero wolves rejected
        Assert.False(WerewolfEngine.StartGame(state, "p1",
            [WerewolfRole.Seer, WerewolfRole.Bodyguard, WerewolfRole.Villager, WerewolfRole.Villager, WerewolfRole.Villager]).IsOk);

        // Valid custom 5-role deck
        var custom = new List<WerewolfRole>
        {
            WerewolfRole.AlphaWolf, WerewolfRole.Seer, WerewolfRole.Bodyguard, WerewolfRole.Witch, WerewolfRole.Jester
        };
        Assert.True(WerewolfEngine.StartGame(state, "p1", custom, new Random(7)).IsOk);
        Assert.Equal(WerewolfPhase.NightActions, state.Phase);

        var seer = state.Players.Single(p => p.Role == WerewolfRole.Seer);
        var view = WerewolfEngine.ToPlayerView(state, seer.Id);
        Assert.Equal(WerewolfRole.Seer, view.MyRole);
        Assert.All(view.Players.Where(p => p.Id != seer.Id), p => Assert.Null(p.RevealedRole));
    }

    [Fact]
    public void NightFlow_BodyguardBlocksBite_SeerInspects_AndWitchHealsOrPoisons()
    {
        var state = CreateRoom(5);
        var custom = new List<WerewolfRole>
        {
            WerewolfRole.Werewolf, WerewolfRole.Seer, WerewolfRole.Bodyguard, WerewolfRole.Witch, WerewolfRole.Villager
        };
        Assert.True(WerewolfEngine.StartGame(state, "p1", custom, new Random(11)).IsOk);

        var wolf = state.Players.Single(p => p.Role == WerewolfRole.Werewolf);
        var seer = state.Players.Single(p => p.Role == WerewolfRole.Seer);
        var guard = state.Players.Single(p => p.Role == WerewolfRole.Bodyguard);
        var witch = state.Players.Single(p => p.Role == WerewolfRole.Witch);
        var villager = state.Players.Single(p => p.Role == WerewolfRole.Villager);

        Assert.True(WerewolfEngine.BodyguardProtect(state, guard.Id, villager.Id).IsOk);
        Assert.True(WerewolfEngine.SeerInspect(state, seer.Id, wolf.Id).IsOk);
        Assert.True(WerewolfEngine.WolfVoteBite(state, wolf.Id, villager.Id).IsOk);

        // Enters NightWitch with 0 victims because Bodyguard saved villager!
        Assert.Equal(WerewolfPhase.NightWitch, state.Phase);
        Assert.Empty(state.PendingWolfVictimIds);

        // Witch poisons wolf -> Villagers win immediately!
        Assert.True(WerewolfEngine.WitchAct(state, witch.Id, null, wolf.Id).IsOk);
        Assert.Equal(WerewolfPhase.GameOver, state.Phase);
        Assert.Equal(WerewolfFaction.Villager, state.WinningFaction);
    }

    [Fact]
    public void JesterLynched_WinsImmediately_AndMayorCountsAsTwoVotes()
    {
        var state = CreateRoom(5);
        var custom = new List<WerewolfRole>
        {
            WerewolfRole.Werewolf, WerewolfRole.Mayor, WerewolfRole.Jester, WerewolfRole.Villager, WerewolfRole.Villager
        };
        Assert.True(WerewolfEngine.StartGame(state, "p1", custom, new Random(20)).IsOk);

        var wolf = state.Players.Single(p => p.Role == WerewolfRole.Werewolf);
        var mayor = state.Players.Single(p => p.Role == WerewolfRole.Mayor);
        var jester = state.Players.Single(p => p.Role == WerewolfRole.Jester);
        var v1 = state.Players.Where(p => p.Role == WerewolfRole.Villager).First();
        var v2 = state.Players.Where(p => p.Role == WerewolfRole.Villager).Last();

        // Night 1: wolf bites v1 -> DayDiscussion
        Assert.True(WerewolfEngine.WolfVoteBite(state, wolf.Id, v1.Id).IsOk);
        Assert.Equal(WerewolfPhase.DayDiscussion, state.Phase);

        Assert.True(WerewolfEngine.StartDayVoting(state, state.Players[0].Id).IsOk);
        // Mayor votes Jester (2 votes) vs wolf & v2 skip (2 skip? wait: jester votes wolf 1, v2 votes jester 1 -> Jester gets 3 votes!)
        Assert.True(WerewolfEngine.CastDayVote(state, mayor.Id, jester.Id).IsOk);
        Assert.True(WerewolfEngine.CastDayVote(state, v2.Id, jester.Id).IsOk);
        Assert.True(WerewolfEngine.CastDayVote(state, wolf.Id, null).IsOk);
        Assert.True(WerewolfEngine.CastDayVote(state, jester.Id, wolf.Id).IsOk);

        Assert.Equal(WerewolfPhase.GameOver, state.Phase);
        Assert.Equal(WerewolfFaction.Neutral, state.WinningFaction);
        Assert.Equal(jester.Id, state.WinnerPlayerId);
    }

    [Fact]
    public void FullBotGame_With8DiverseRoles_CompletesCleanly()
    {
        var state = WerewolfEngine.CreateRoom("WWBOT", "host", "Host");
        for (var i = 0; i < 7; i++)
            Assert.True(WerewolfEngine.AddBot(state, "host").IsOk);
        state.Players[0].IsBot = true;

        var roles = WerewolfEngine.BuildRecommendedRoles(8);
        Assert.True(WerewolfEngine.StartGame(state, "host", roles, new Random(77)).IsOk);

        var rng = new Random(99);
        var safety = 0;
        while (state.Phase != WerewolfPhase.GameOver && safety++ < 600)
        {
            Assert.True(WerewolfEngine.StepOneBotAction(state, rng));
        }

        Assert.Equal(WerewolfPhase.GameOver, state.Phase);
        Assert.NotNull(state.WinningFaction);
    }
}
