using BoardGame.Engine;
using Xunit;

namespace BoardGame.Engine.Tests;

public class GameEngineSmokeTests
{
    [Fact]
    public void ExplodingKittensDescriptor_StartsInWaitingForPlayersAtVersionZero()
    {
        var descriptor = EngineDescriptor.ExplodingKittens;

        Assert.Equal("exploding-kittens", descriptor.GameCode);
        Assert.Equal(GamePhase.WaitingForPlayers, descriptor.InitialPhase);
        Assert.Equal(0, descriptor.InitialStateVersion);
    }

    [Fact]
    public void GamePhase_ContainsAllArchitectureMvpPhases()
    {
        var phases = Enum.GetValues<GamePhase>();

        Assert.Equal(7, phases.Length);
        Assert.Contains(GamePhase.WaitingForPlayers, phases);
        Assert.Contains(GamePhase.TurnActionWindow, phases);
        Assert.Contains(GamePhase.ReactionWindowNope, phases);
        Assert.Contains(GamePhase.PendingChoiceTarget, phases);
        Assert.Contains(GamePhase.PendingChoiceDefuse, phases);
        Assert.Contains(GamePhase.PlayerEliminated, phases);
        Assert.Contains(GamePhase.GameOver, phases);
    }
}
