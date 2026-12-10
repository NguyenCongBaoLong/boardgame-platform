namespace BoardGame.Engine.Models;

public sealed record GameEvent(
    long Seq,
    DateTimeOffset TimestampUtc,
    string Type,
    string Message,
    string? ActorPlayerId = null);
