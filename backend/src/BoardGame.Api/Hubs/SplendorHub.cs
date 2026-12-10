using BoardGame.Api.Contracts;
using BoardGame.Api.Services;
using BoardGame.Engine;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Hubs;

public sealed class SplendorHub : Hub
{
    private readonly SplendorRoomManager _roomManager;

    public SplendorHub(SplendorRoomManager roomManager)
    {
        _roomManager = roomManager;
    }

    public Task<HubActionResult> ConnectToRoom(string roomCode, string playerId, string reconnectToken) =>
        _roomManager.ConnectPlayerAsync(Context.ConnectionId, roomCode, playerId, reconnectToken);

    public Task<HubActionResult> StartGame() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SplendorEngine.StartGame(state, playerId));

    public Task<HubActionResult> AddBot() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SplendorEngine.AddBot(state, playerId));

    public Task<HubActionResult> RemoveBot(string botPlayerId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SplendorEngine.RemoveBot(state, playerId, botPlayerId));

    public Task<HubActionResult> TakeDifferentGems(List<SplendorGem> gems) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SplendorEngine.TakeDifferentGems(state, playerId, gems ?? []));

    public Task<HubActionResult> TakeTwoSameGems(SplendorGem gem) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SplendorEngine.TakeTwoSameGems(state, playerId, gem));

    public Task<HubActionResult> ReserveCard(string? marketCardId, int? blindTier) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SplendorEngine.ReserveCard(state, playerId, marketCardId, blindTier));

    public Task<HubActionResult> BuyCard(string cardId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SplendorEngine.BuyCard(state, playerId, cardId));

    public Task<HubActionResult> DiscardToken(SplendorGem gem) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SplendorEngine.DiscardToken(state, playerId, gem));

    public Task<HubActionResult> ChooseNoble(string nobleId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SplendorEngine.ChooseNoble(state, playerId, nobleId));

    public Task<HubActionResult> RestartGame() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => SplendorEngine.RestartGame(state, playerId));

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await _roomManager.DisconnectPlayerAsync(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}
