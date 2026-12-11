using BoardGame.Api.Contracts;
using BoardGame.Api.Services;
using BoardGame.Engine;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Hubs;

public sealed class AvalonHub : Hub
{
    private readonly AvalonRoomManager _roomManager;

    public AvalonHub(AvalonRoomManager roomManager)
    {
        _roomManager = roomManager;
    }

    public Task<HubActionResult> ConnectToRoom(string roomCode, string playerId, string reconnectToken) =>
        _roomManager.ConnectPlayerAsync(Context.ConnectionId, roomCode, playerId, reconnectToken);

    public Task<HubActionResult> StartGame() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => AvalonEngine.StartGame(state, playerId));

    public Task<HubActionResult> AddBot() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => AvalonEngine.AddBot(state, playerId));

    public Task<HubActionResult> RemoveBot(string botPlayerId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => AvalonEngine.RemoveBot(state, playerId, botPlayerId));

    public Task<HubActionResult> ProposeTeam(List<string> selectedPlayerIds) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => AvalonEngine.ProposeTeam(state, playerId, selectedPlayerIds ?? []));

    public Task<HubActionResult> SubmitTeamVote(bool approve) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => AvalonEngine.SubmitTeamVote(state, playerId, approve));

    public Task<HubActionResult> SubmitQuestCard(bool success) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => AvalonEngine.SubmitQuestCard(state, playerId, success));

    public Task<HubActionResult> Assassinate(string targetPlayerId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => AvalonEngine.Assassinate(state, playerId, targetPlayerId));

    public Task<HubActionResult> UseLadyOfTheLake(string targetPlayerId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => AvalonEngine.UseLadyOfTheLake(state, playerId, targetPlayerId));

    public Task<HubActionResult> RestartGame() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => AvalonEngine.RestartGame(state, playerId));

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await _roomManager.DisconnectPlayerAsync(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}
