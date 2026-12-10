using BoardGame.Api.Contracts;
using BoardGame.Api.Services;
using BoardGame.Engine;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Hubs;

public sealed class SkullHub : Hub
{
    private readonly SkullRoomManager _roomManager;

    public SkullHub(SkullRoomManager roomManager)
    {
        _roomManager = roomManager;
    }

    public Task<HubActionResult> ConnectToRoom(string roomCode, string playerId, string reconnectToken) =>
        _roomManager.ConnectPlayerAsync(Context.ConnectionId, roomCode, playerId, reconnectToken);

    public Task<HubActionResult> StartGame() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SkullEngine.StartGame(state, playerId));

    public Task<HubActionResult> AddBot() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SkullEngine.AddBot(state, playerId));

    public Task<HubActionResult> RemoveBot(string botPlayerId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SkullEngine.RemoveBot(state, playerId, botPlayerId));

    public Task<HubActionResult> PlaceDisc(SkullDiscType discType) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SkullEngine.PlaceDisc(state, playerId, discType));

    public Task<HubActionResult> PlaceBid(int bidAmount) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SkullEngine.PlaceBid(state, playerId, bidAmount));

    public Task<HubActionResult> PassBid() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SkullEngine.PassBid(state, playerId));

    public Task<HubActionResult> RevealTopDisc(string targetPlayerId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SkullEngine.RevealTopDisc(state, playerId, targetPlayerId));

    public Task<HubActionResult> ChooseDiscToLose(SkullDiscType discType) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SkullEngine.ChooseDiscToLose(state, playerId, discType));

    public Task<HubActionResult> StartNextRound() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SkullEngine.StartNextRound(state, playerId));

    public Task<HubActionResult> RestartGame() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SkullEngine.RestartGame(state, playerId));

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await _roomManager.DisconnectPlayerAsync(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}
