using BoardGame.Api.Contracts;
using BoardGame.Api.Services;
using BoardGame.Engine.Bang;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Hubs;

public sealed class BangHub : Hub
{
    private readonly BangRoomManager _roomManager;
    private readonly BangEngine _engine;

    public BangHub(BangRoomManager roomManager, BangEngine engine)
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

    public Task<HubActionResult> ChooseCharacter(string characterId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) =>
                Enum.TryParse<BangCharacterId>(characterId, ignoreCase: true, out var parsed)
                    ? _engine.ChooseCharacter(state, playerId, parsed)
                    : BoardGame.Engine.Models.EngineResult.Fail("Nhân vật không hợp lệ."));

    public Task<HubActionResult> AddBot() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.AddBot(state, playerId));

    public Task<HubActionResult> RemoveBot(string botPlayerId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.RemoveBot(state, playerId, botPlayerId));

    public Task<HubActionResult> PlayCard(
        string cardId,
        string? targetPlayerId = null,
        string? targetEquipmentCardId = null) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.PlayCard(state, playerId, cardId, targetPlayerId, targetEquipmentCardId));

    public Task<HubActionResult> RespondUseBarrel() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.RespondUseBarrel(state, playerId));

    public Task<HubActionResult> RespondPlayCard(string cardId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.RespondPlayCard(state, playerId, cardId));

    public Task<HubActionResult> RespondTakeHit() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.RespondTakeHit(state, playerId));

    public Task<HubActionResult> PickGeneralStoreCard(string cardId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.PickGeneralStoreCard(state, playerId, cardId));

    public Task<HubActionResult> EndTurn() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.EndTurn(state, playerId));

    public Task<HubActionResult> DiscardCard(string cardId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.DiscardCard(state, playerId, cardId));

    public Task<HubActionResult> SidKetchumHeal(string cardId1, string cardId2) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => _engine.SidKetchumHeal(state, playerId, cardId1, cardId2));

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
