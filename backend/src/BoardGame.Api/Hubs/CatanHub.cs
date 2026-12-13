using BoardGame.Api.Contracts;
using BoardGame.Api.Services;
using BoardGame.Engine;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Hubs;

public sealed class CatanHub : Hub
{
    private readonly CatanRoomManager _roomManager;

    public CatanHub(CatanRoomManager roomManager) => _roomManager = roomManager;

    public Task<HubActionResult> ConnectToRoom(string roomCode, string playerId, string reconnectToken) =>
        _roomManager.ConnectPlayerAsync(Context.ConnectionId, roomCode, playerId, reconnectToken);

    public Task<HubActionResult> PlaceSettlement(int vertexId) =>
        _roomManager.ExecuteCommandAsync(Context.ConnectionId, (s, pid) => CatanEngine.PlaceSettlement(s, pid, vertexId));

    public Task<HubActionResult> PlaceRoad(int edgeId) =>
        _roomManager.ExecuteCommandAsync(Context.ConnectionId, (s, pid) => CatanEngine.PlaceRoad(s, pid, edgeId));

    public Task<HubActionResult> UpgradeCity(int vertexId) =>
        _roomManager.ExecuteCommandAsync(Context.ConnectionId, (s, pid) => CatanEngine.UpgradeCity(s, pid, vertexId));

    public Task<HubActionResult> RollDice() =>
        _roomManager.ExecuteCommandAsync(Context.ConnectionId, (s, pid) => CatanEngine.RollDice(s, pid));

    public Task<HubActionResult> MoveRobber(int hexId) =>
        _roomManager.ExecuteCommandAsync(Context.ConnectionId, (s, pid) => CatanEngine.MoveRobber(s, pid, hexId));

    public Task<HubActionResult> BankTrade(CatanResource give, CatanResource receive) =>
        _roomManager.ExecuteCommandAsync(Context.ConnectionId, (s, pid) => CatanEngine.BankTrade(s, pid, give, receive));

    public Task<HubActionResult> OfferTrade(string toPlayerId, CatanResource give, int giveAmt, CatanResource want, int wantAmt) =>
        _roomManager.ExecuteCommandAsync(Context.ConnectionId, (s, pid) => CatanEngine.OfferTrade(s, pid, toPlayerId, give, giveAmt, want, wantAmt));

    public Task<HubActionResult> AcceptTrade(string tradeId) =>
        _roomManager.ExecuteCommandAsync(Context.ConnectionId, (s, pid) => CatanEngine.AcceptTrade(s, pid, tradeId));

    public Task<HubActionResult> RejectTrade(string tradeId) =>
        _roomManager.ExecuteCommandAsync(Context.ConnectionId, (s, pid) => CatanEngine.RejectTrade(s, pid, tradeId));

    public Task<HubActionResult> BuyDevCard() =>
        _roomManager.ExecuteCommandAsync(Context.ConnectionId, (s, pid) => CatanEngine.BuyDevCard(s, pid));

    public Task<HubActionResult> PlayDevCard(CatanDevCardKind kind, CatanResource? chosenRes = null) =>
        _roomManager.ExecuteCommandAsync(Context.ConnectionId, (s, pid) => CatanEngine.PlayDevCard(s, pid, kind, chosenRes));

    public Task<HubActionResult> EndTurn() =>
        _roomManager.ExecuteCommandAsync(Context.ConnectionId, (s, pid) => CatanEngine.EndTurn(s, pid));

    public Task<HubActionResult> RestartGame() =>
        _roomManager.ExecuteCommandAsync(Context.ConnectionId, (s, pid) => CatanEngine.RestartGame(s, pid));

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await _roomManager.DisconnectPlayerAsync(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}
