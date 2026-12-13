using BoardGame.Api.Contracts;
using BoardGame.Api.Services;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Hubs;

public sealed class PartyHub : Hub
{
    private readonly PartyRoomManager _partyManager;

    public PartyHub(PartyRoomManager partyManager)
    {
        _partyManager = partyManager;
    }

    public Task<HubActionResult> ConnectToParty(string roomCode, string memberId, string reconnectToken) =>
        _partyManager.ConnectMemberAsync(Context.ConnectionId, roomCode, memberId, reconnectToken);

    public Task<HubActionResult> SelectGame(string gameType) =>
        _partyManager.SelectGameAsync(Context.ConnectionId, gameType);

    public Task<HubActionResult> ToggleExpansion(string expansionId) =>
        _partyManager.ToggleExpansionAsync(Context.ConnectionId, expansionId);

    public Task<HubActionResult> SetWerewolfRoles(List<string> roles) =>
        _partyManager.SetWerewolfRolesAsync(Context.ConnectionId, roles ?? []);

    public Task<HubActionResult> AddBot() =>
        _partyManager.AddBotAsync(Context.ConnectionId);

    public Task<HubActionResult> RemoveBot(string botId) =>
        _partyManager.RemoveBotAsync(Context.ConnectionId, botId);

    public Task<HubActionResult> StartSelectedGame() =>
        _partyManager.StartSelectedGameAsync(Context.ConnectionId);

    public Task<HubActionResult> ReturnToLobby() =>
        _partyManager.ReturnToLobbyAsync(Context.ConnectionId);

    public Task<HubActionResult> LeaveParty() =>
        _partyManager.LeaveMemberAsync(Context.ConnectionId);

    public Task<HubActionResult> KickMember(string targetMemberId) =>
        _partyManager.KickMemberAsync(Context.ConnectionId, targetMemberId);

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await _partyManager.DisconnectMemberAsync(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}
