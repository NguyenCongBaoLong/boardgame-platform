using BoardGame.Api.Contracts;
using BoardGame.Api.Services;
using BoardGame.Engine;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Hubs;

public sealed class RaptorHub : Hub
{
    private readonly RaptorRoomManager _roomManager;

    public RaptorHub(RaptorRoomManager roomManager) => _roomManager = roomManager;

    public Task<HubActionResult> ConnectToRoom(string roomCode, string playerId, string reconnectToken) =>
        _roomManager.ConnectPlayerAsync(Context.ConnectionId, roomCode, playerId, reconnectToken);

    public Task<HubActionResult> ChooseCard(int cardNumber) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => RaptorEngine.ChooseCard(state, playerId, cardNumber));

    public Task<HubActionResult> PerformAction(string actionType, string? unitId = null, int? targetRow = null, int? targetCol = null) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => RaptorEngine.PerformAction(state, playerId, actionType, unitId, targetRow, targetCol));

    public Task<HubActionResult> EndActions() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => RaptorEngine.EndActions(state, playerId));

    public Task<HubActionResult> RestartGame() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => RaptorEngine.RestartGame(state, playerId));

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await _roomManager.DisconnectPlayerAsync(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}
