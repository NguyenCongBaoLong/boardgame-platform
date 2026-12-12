using BoardGame.Api.Contracts;
using BoardGame.Api.Services;
using BoardGame.Engine;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Hubs;

public sealed class SevenRoninHub : Hub
{
    private readonly SevenRoninRoomManager _roomManager;

    public SevenRoninHub(SevenRoninRoomManager roomManager) => _roomManager = roomManager;

    public Task<HubActionResult> ConnectToRoom(string roomCode, string playerId, string reconnectToken) =>
        _roomManager.ConnectPlayerAsync(Context.ConnectionId, roomCode, playerId, reconnectToken);

    public Task<HubActionResult> SubmitRoninDeployment(Dictionary<string, int> warriorToArea) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SevenRoninEngine.SubmitRoninDeployment(state, playerId, warriorToArea ?? []));

    public Task<HubActionResult> SubmitNinjaDeployment(Dictionary<int, int> areaToNinjaCount) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SevenRoninEngine.SubmitNinjaDeployment(state, playerId, areaToNinjaCount ?? []));

    public Task<HubActionResult> RestartGame() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SevenRoninEngine.RestartGame(state, playerId));

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await _roomManager.DisconnectPlayerAsync(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}
