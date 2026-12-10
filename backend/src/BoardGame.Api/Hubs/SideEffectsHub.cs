using BoardGame.Api.Contracts;
using BoardGame.Api.Services;
using BoardGame.Engine;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Hubs;

public sealed class SideEffectsHub : Hub
{
    private readonly SideEffectsRoomManager _roomManager;

    public SideEffectsHub(SideEffectsRoomManager roomManager)
    {
        _roomManager = roomManager;
    }

    public Task<HubActionResult> ConnectToRoom(string roomCode, string playerId, string reconnectToken) =>
        _roomManager.ConnectPlayerAsync(Context.ConnectionId, roomCode, playerId, reconnectToken);

    public Task<HubActionResult> StartGame() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SideEffectsEngine.StartGame(state, playerId));

    public Task<HubActionResult> AddBot() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SideEffectsEngine.AddBot(state, playerId));

    public Task<HubActionResult> RemoveBot(string botPlayerId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SideEffectsEngine.RemoveBot(state, playerId, botPlayerId));

    public Task<HubActionResult> PlayCard(
        string cardId,
        string? targetPlayerId,
        DisorderKind? targetDisorder) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SideEffectsEngine.PlayCard(state, playerId, cardId, targetPlayerId, targetDisorder));

    public Task<HubActionResult> EndTurn() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SideEffectsEngine.EndTurn(state, playerId));

    public Task<HubActionResult> DiscardCard(string cardId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SideEffectsEngine.DiscardCard(state, playerId, cardId));

    public Task<HubActionResult> CycleCard(string cardId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SideEffectsEngine.CycleCard(state, playerId, cardId));

    public Task<HubActionResult> ProposeTrade(string toPlayerId, string offeredCardId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SideEffectsEngine.ProposeTrade(state, playerId, toPlayerId, offeredCardId));

    public Task<HubActionResult> AcceptTrade(string tradeId, string returnCardId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SideEffectsEngine.AcceptTrade(state, playerId, tradeId, returnCardId));

    public Task<HubActionResult> DeclineTrade(string tradeId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SideEffectsEngine.DeclineTrade(state, playerId, tradeId));

    public Task<HubActionResult> RestartGame() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SideEffectsEngine.RestartGame(state, playerId));

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await _roomManager.DisconnectPlayerAsync(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}
