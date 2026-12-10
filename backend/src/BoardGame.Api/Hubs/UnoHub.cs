using BoardGame.Api.Contracts;
using BoardGame.Api.Services;
using BoardGame.Engine.Uno;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Hubs;

public sealed class UnoHub : Hub
{
    private readonly UnoRoomManager _roomManager;
    private readonly UnoEngine _engine;

    public UnoHub(UnoRoomManager roomManager, UnoEngine engine)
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

    public Task<HubActionResult> PlayCard(string cardId, UnoColor? chosenWildColor = null) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.PlayCard(state, playerId, cardId, chosenWildColor));

    public Task<HubActionResult> DrawCard() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.DrawCard(state, playerId));

    public Task<HubActionResult> PassTurn() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.PassTurn(state, playerId));

    public Task<HubActionResult> CallUno() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.CallUno(state, playerId));

    public Task<HubActionResult> CatchUno(string targetPlayerId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.CatchUno(state, playerId, targetPlayerId));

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
