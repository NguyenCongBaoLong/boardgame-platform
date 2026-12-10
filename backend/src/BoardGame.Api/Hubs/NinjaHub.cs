using BoardGame.Api.Contracts;
using BoardGame.Api.Services;
using BoardGame.Engine.Ninja;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Hubs;

public sealed class NinjaHub : Hub
{
    private readonly NinjaRoomManager _roomManager;
    private readonly NinjaEngine _engine;

    public NinjaHub(NinjaRoomManager roomManager, NinjaEngine engine)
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

    public Task<HubActionResult> StartNextRound() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.StartNextRound(state, playerId));

    public Task<HubActionResult> AddBot() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.AddBot(state, playerId));

    public Task<HubActionResult> RemoveBot(string botPlayerId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.RemoveBot(state, playerId, botPlayerId));

    public Task<HubActionResult> SubmitDraftPick(string cardId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.SubmitDraftPick(state, playerId, cardId));

    public Task<HubActionResult> PlayNightCard(
        string cardId,
        string? targetPlayerId = null,
        string? secondTargetPlayerId = null) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.PlayNightCard(state, playerId, cardId, targetPlayerId, secondTargetPlayerId));

    public Task<HubActionResult> PassNightStep() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.PassNightStep(state, playerId));

    public Task<HubActionResult> ResolveShinobiDecision(bool killTarget) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.ResolveShinobiDecision(state, playerId, killTarget));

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
