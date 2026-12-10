namespace BoardGame.Api.Contracts;

public sealed record CreateRoomRequest(string DisplayName);

public sealed record JoinRoomRequest(string DisplayName);

public sealed record RoomAuthResponse(
    string RoomCode,
    string PlayerId,
    string ReconnectToken,
    string DisplayName);

public sealed record HubActionResult(bool Ok, string? Error = null)
{
    public static HubActionResult Success() => new(true);
    public static HubActionResult Fail(string error) => new(false, error);
}
