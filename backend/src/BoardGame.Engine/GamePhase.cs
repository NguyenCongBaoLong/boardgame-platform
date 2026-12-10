namespace BoardGame.Engine;

/// <summary>
/// Core lifecycle phases for Exploding Kittens matches as defined in docs/architecture.md.
/// </summary>
public enum GamePhase
{
    WaitingForPlayers,
    TurnActionWindow,
    ReactionWindowNope,
    PendingChoiceTarget,
    PendingChoiceDefuse,
    PlayerEliminated,
    GameOver
}
