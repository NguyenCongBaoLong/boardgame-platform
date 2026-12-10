using BoardGame.Engine;
using Xunit;

namespace BoardGame.Engine.Tests;

public class AvalonEngineTests
{
    private static AvalonRoomState CreateStartedRoom(int playerCount, int seed = 42)
    {
        var state = AvalonEngine.CreateRoom("AVL01", "p1", "Alice");
        for (var i = 2; i <= playerCount; i++)
        {
            Assert.True(AvalonEngine.AddPlayer(state, $"p{i}", $"Player{i}").IsOk);
        }
        Assert.True(AvalonEngine.StartGame(state, "p1", new Random(seed)).IsOk);
        return state;
    }

    [Fact]
    public void NightIntel_FollowsOfficialRules_AndHidesOtherRolesUntilGameOver()
    {
        var state = CreateStartedRoom(10, seed: 7);

        var merlin = state.Players.Single(p => p.Role == AvalonRole.Merlin);
        var percival = state.Players.Single(p => p.Role == AvalonRole.Percival);
        var mordred = state.Players.Single(p => p.Role == AvalonRole.Mordred);
        var oberon = state.Players.Single(p => p.Role == AvalonRole.Oberon);
        var assassin = state.Players.Single(p => p.Role == AvalonRole.Assassin);
        var morgana = state.Players.Single(p => p.Role == AvalonRole.Morgana);

        var merlinView = AvalonEngine.ToPlayerView(state, merlin.Id);
        // Merlin sees Assassin, Morgana, Oberon — NOT Mordred
        var merlinTargets = merlinView.KnownIntel.Select(k => k.PlayerId).ToHashSet();
        Assert.Contains(assassin.Id, merlinTargets);
        Assert.Contains(morgana.Id, merlinTargets);
        Assert.Contains(oberon.Id, merlinTargets);
        Assert.DoesNotContain(mordred.Id, merlinTargets);

        // Anti-cheat: other players' exact roles must be null during game
        Assert.All(merlinView.Players.Where(p => p.Id != merlin.Id), p => Assert.Null(p.RevealedRole));

        // Percival sees exactly Merlin and Morgana
        var percivalView = AvalonEngine.ToPlayerView(state, percival.Id);
        var percivalTargets = percivalView.KnownIntel.Select(k => k.PlayerId).ToHashSet();
        Assert.Equal(2, percivalTargets.Count);
        Assert.Contains(merlin.Id, percivalTargets);
        Assert.Contains(morgana.Id, percivalTargets);

        // Assassin sees Morgana and Mordred, NOT Oberon
        var assassinView = AvalonEngine.ToPlayerView(state, assassin.Id);
        var assassinTargets = assassinView.KnownIntel.Select(k => k.PlayerId).ToHashSet();
        Assert.Contains(morgana.Id, assassinTargets);
        Assert.Contains(mordred.Id, assassinTargets);
        Assert.DoesNotContain(oberon.Id, assassinTargets);

        // Oberon sees nobody
        var oberonView = AvalonEngine.ToPlayerView(state, oberon.Id);
        Assert.Empty(oberonView.KnownIntel);
    }

    [Fact]
    public void FiveConsecutiveRejectedProposals_CausesEvilVictory()
    {
        var state = CreateStartedRoom(5, seed: 11);

        for (var round = 1; round <= 5; round++)
        {
            Assert.Equal(AvalonPhase.TeamBuilding, state.Phase);
            var leader = state.Players[state.LeaderIndex];
            var team = state.Players.Take(2).Select(p => p.Id).ToList();
            Assert.True(AvalonEngine.ProposeTeam(state, leader.Id, team).IsOk);
            Assert.Equal(AvalonPhase.TeamVoting, state.Phase);

            foreach (var p in state.Players)
            {
                Assert.True(AvalonEngine.SubmitTeamVote(state, p.Id, approve: false).IsOk);
            }
        }

        Assert.Equal(AvalonPhase.GameOver, state.Phase);
        Assert.Equal(AvalonAlignment.Evil, state.WinningAlignment);
    }

    [Fact]
    public void GoodPlayerCannotPlayFail_AndAssassinationDecidesWinner()
    {
        var state = CreateStartedRoom(5, seed: 99);
        var goodPlayers = state.Players.Where(p => p.Alignment == AvalonAlignment.Good).ToList();
        var merlin = state.Players.Single(p => p.Role == AvalonRole.Merlin);
        var assassin = state.Players.Single(p => p.Role == AvalonRole.Assassin);

        // Run 3 successful quests with all Good players
        for (var q = 0; q < 3; q++)
        {
            var leader = state.Players[state.LeaderIndex];
            var reqSize = state.Quests[state.CurrentQuestIndex].RequiredTeamSize;
            var team = goodPlayers.Take(reqSize).Select(p => p.Id).ToList();

            Assert.True(AvalonEngine.ProposeTeam(state, leader.Id, team).IsOk);
            foreach (var p in state.Players)
                Assert.True(AvalonEngine.SubmitTeamVote(state, p.Id, approve: true).IsOk);

            Assert.Equal(AvalonPhase.QuestExecution, state.Phase);

            // Good player attempting Fail must be rejected
            var failAttempt = AvalonEngine.SubmitQuestCard(state, team[0], success: false);
            Assert.False(failAttempt.IsOk);

            foreach (var memberId in team)
                Assert.True(AvalonEngine.SubmitQuestCard(state, memberId, success: true).IsOk);
        }

        // Good scored 3 -> must enter Assassination phase!
        Assert.Equal(AvalonPhase.Assassination, state.Phase);

        // Assassin kills Merlin -> Evil steals the win!
        Assert.True(AvalonEngine.Assassinate(state, assassin.Id, merlin.Id).IsOk);
        Assert.Equal(AvalonPhase.GameOver, state.Phase);
        Assert.Equal(AvalonAlignment.Evil, state.WinningAlignment);

        // GameOver reveals all roles
        var endView = AvalonEngine.ToPlayerView(state, goodPlayers[0].Id);
        Assert.All(endView.Players, p => Assert.NotNull(p.RevealedRole));
    }

    [Fact]
    public void Quest4WithSevenPlayers_RequiresTwoFailsToFail()
    {
        var state = CreateStartedRoom(7, seed: 21);
        Assert.Equal(2, state.Quests[3].RequiredFails);
        Assert.Equal(1, state.Quests[0].RequiredFails);
    }

    [Fact]
    public void AllBotGame_CompletesCleanly()
    {
        var state = AvalonEngine.CreateRoom("AVLBOT", "host", "Host");
        for (var i = 0; i < 4; i++)
            Assert.True(AvalonEngine.AddBot(state, "host").IsOk);

        // Turn host into bot for full automated simulation
        state.Players[0].IsBot = true;
        Assert.True(AvalonEngine.StartGame(state, "host", new Random(123)).IsOk);

        var rng = new Random(456);
        var safety = 0;
        while (state.Phase != AvalonPhase.GameOver && safety++ < 400)
        {
            Assert.True(AvalonEngine.StepOneBotAction(state, rng));
        }

        Assert.Equal(AvalonPhase.GameOver, state.Phase);
        Assert.NotNull(state.WinningAlignment);
    }

    [Fact]
    public void TeamVotes_AreHiddenFromOtherPlayers_BothDuringAndAfterVoting()
    {
        var state = CreateStartedRoom(5, seed: 55);
        var leader = state.Players[state.LeaderIndex];
        var team = state.Players.Take(2).Select(p => p.Id).ToList();
        Assert.True(AvalonEngine.ProposeTeam(state, leader.Id, team).IsOk);

        // First player votes Approve; another player checks view during voting
        Assert.True(AvalonEngine.SubmitTeamVote(state, "p1", true).IsOk);
        var midView = AvalonEngine.ToPlayerView(state, "p2");
        Assert.Null(midView.Players.Single(p => p.Id == "p1").LastVote);

        // Remaining players vote (3 approve, 2 reject)
        Assert.True(AvalonEngine.SubmitTeamVote(state, "p2", false).IsOk);
        Assert.True(AvalonEngine.SubmitTeamVote(state, "p3", true).IsOk);
        Assert.True(AvalonEngine.SubmitTeamVote(state, "p4", false).IsOk);
        Assert.True(AvalonEngine.SubmitTeamVote(state, "p5", true).IsOk);

        var postView = AvalonEngine.ToPlayerView(state, "p2");
        Assert.Equal(AvalonPhase.QuestExecution, postView.Phase);
        // No individual votes leaked on player cards or vote history
        Assert.All(postView.Players, p => Assert.Null(p.LastVote));
        Assert.NotNull(postView.LastVoteRound);
        Assert.Equal(3, postView.LastVoteRound!.ApproveCount);
        Assert.Equal(2, postView.LastVoteRound.RejectCount);
        Assert.Empty(postView.LastVoteRound.Votes);
    }
}
