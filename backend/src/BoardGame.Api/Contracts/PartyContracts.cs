namespace BoardGame.Api.Contracts;

public sealed record PartyMemberSeed(
    string PartyMemberId,
    string DisplayName,
    bool IsHost,
    bool IsBot);

public sealed record PartyGameCredentials(
    string GameRoomCode,
    string GamePlayerId,
    string GameReconnectToken,
    string DisplayName);

public sealed record PartyGameLaunchResult(
    bool Ok,
    string? GameRoomCode,
    Dictionary<string, PartyGameCredentials> MemberCredentials,
    string? Error = null)
{
    public static PartyGameLaunchResult Fail(string error) => new(false, null, [], error);
}
