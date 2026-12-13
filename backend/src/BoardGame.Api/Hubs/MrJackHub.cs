using BoardGame.Api.Contracts;
using BoardGame.Api.Services;
using BoardGame.Engine;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Hubs;

public sealed class MrJackHub : Hub
{
    private readonly MrJackRoomManager _roomManager;

    public MrJackHub(MrJackRoomManager roomManager) => _roomManager = roomManager;

    public Task<HubActionResult> ConnectToRoom(string roomCode, string playerId, string reconnectToken) =>
        _roomManager.ConnectPlayerAsync(Context.ConnectionId, roomCode, playerId, reconnectToken);

    public Task<HubActionResult> MoveCharacter(string charId, int targetRow, int targetCol) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => MrJackEngine.MoveCharacter(state, playerId, charId, targetRow, targetCol));

    public Task<HubActionResult> ToggleLamp(int row, int col) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => MrJackEngine.ToggleLamp(state, playerId, row, col));

    public Task<HubActionResult> SkipLewisLamp() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => MrJackEngine.SkipLewisLamp(state, playerId));

    public Task<HubActionResult> AccuseCharacter(string suspectCharId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => MrJackEngine.AccuseCharacter(state, playerId, suspectCharId));

    public Task<HubActionResult> RestartGame() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => MrJackEngine.RestartGame(state, playerId));

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await _roomManager.DisconnectPlayerAsync(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}
