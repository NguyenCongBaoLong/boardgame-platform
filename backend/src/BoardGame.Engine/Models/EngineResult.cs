namespace BoardGame.Engine.Models;

public sealed record EngineResult(
    bool Success,
    string? Error = null,
    bool StartOrResetReactionTimer = false,
    bool CancelReactionTimer = false)
{
    public static EngineResult Ok(
        bool startOrResetReactionTimer = false,
        bool cancelReactionTimer = false) =>
        new(true, null, startOrResetReactionTimer, cancelReactionTimer);

    public static EngineResult Fail(string error) =>
        new(false, error);
}
