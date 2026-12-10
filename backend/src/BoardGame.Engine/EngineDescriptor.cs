namespace BoardGame.Engine;

/// <summary>
/// Lightweight engine metadata and initial match state factory.
/// </summary>
public sealed record EngineDescriptor(string GameCode, GamePhase InitialPhase, int InitialStateVersion)
{
    public static EngineDescriptor ExplodingKittens { get; } =
        new("exploding-kittens", GamePhase.WaitingForPlayers, 0);
}
