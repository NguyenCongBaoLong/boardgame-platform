using BoardGame.Api.Contracts;
using BoardGame.Api.Services;
using BoardGame.Engine.Nana;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Hubs;

public sealed class NanaHub : Hub
{
    private readonly NanaRoomManager _roomManager;
    private readonly NanaEngine _engine;

    public NanaHub(NanaRoomManager roomManager, NanaEngine engine)
    {
        _roomManager = roomManager;
        _engine = engine;
    }

    public Task<HubActionResult> ConnectToRoom(string roomCode, string playerId, string reconnectToken) =>
        _roomManager.ConnectPlayerAsync(Context.ConnectionId, roomCode, playerId, reconnectToken);

    public Task<HubActionResult> StartGame() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.StartGame(state, playerId));

    public Task<HubActionResult> AddBot() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.AddBot(state, playerId));

    public Task<HubActionResult> RemoveBot(string botPlayerId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.RemoveBot(state, playerId, botPlayerId));

    public Task<HubActionResult> RevealCenter(int slotIndex) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.RevealCenter(state, playerId, slotIndex));

    public Task<HubActionResult> RevealPlayerExtreme(string targetPlayerId, bool highest) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.RevealPlayerExtreme(state, playerId, targetPlayerId, highest));

    public Task<HubActionResult> RestartGame() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.RestartGame(state, playerId));

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await _roomManager.DisconnectPlayerAsync(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}
