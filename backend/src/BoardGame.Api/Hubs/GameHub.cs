using BoardGame.Api.Contracts;
using BoardGame.Api.Services;
using BoardGame.Engine;
using BoardGame.Engine.Cards;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Hubs;

public sealed class GameHub : Hub
{
    private readonly RoomManager _roomManager;
    private readonly ExplodingKittensEngine _engine;

    public GameHub(RoomManager roomManager, ExplodingKittensEngine engine)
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

    public Task<HubActionResult> PlayCards(List<string> cardIds, string? targetPlayerId = null) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.PlayCards(state, playerId, cardIds, targetPlayerId));

    public Task<HubActionResult> DrawCard() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.DrawCard(state, playerId));

    public Task<HubActionResult> PlayNope(string nopeCardId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.PlayNope(state, playerId, nopeCardId));

    public Task<HubActionResult> PassNope() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.PassNope(state, playerId));

    public Task<HubActionResult> SelectTarget(string targetPlayerId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.SelectTarget(state, playerId, targetPlayerId));

    public Task<HubActionResult> GiveFavorCard(string cardId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.GiveFavorCard(state, playerId, cardId));

    public Task<HubActionResult> ResolveThreeOfAKind(string targetPlayerId, CardType requestedCardType) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.ResolveThreeOfAKind(state, playerId, targetPlayerId, requestedCardType));

    public Task<HubActionResult> PickDiscardCard(string cardId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.PickDiscardCard(state, playerId, cardId));

    public Task<HubActionResult> ReinsertExplodingKitten(int insertIndex) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.ReinsertExplodingKitten(state, playerId, insertIndex));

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
