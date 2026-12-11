using BoardGame.Api.Contracts;
using BoardGame.Api.Services;
using BoardGame.Engine;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Hubs;

public sealed class WerewolfHub : Hub
{
    private readonly WerewolfRoomManager _roomManager;

    public WerewolfHub(WerewolfRoomManager roomManager)
    {
        _roomManager = roomManager;
    }

    public Task<HubActionResult> ConnectToRoom(string roomCode, string playerId, string reconnectToken) =>
        _roomManager.ConnectPlayerAsync(Context.ConnectionId, roomCode, playerId, reconnectToken);

    public Task<HubActionResult> CupidLink(string partnerAId, string partnerBId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => WerewolfEngine.CupidLink(state, playerId, partnerAId, partnerBId));

    public Task<HubActionResult> BodyguardProtect(string targetId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => WerewolfEngine.BodyguardProtect(state, playerId, targetId));

    public Task<HubActionResult> SeerInspect(string targetId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => WerewolfEngine.SeerInspect(state, playerId, targetId));

    public Task<HubActionResult> WolfSeerInspect(string targetId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => WerewolfEngine.WolfSeerInspect(state, playerId, targetId));

    public Task<HubActionResult> WolfVoteBite(string targetId, bool useAlphaCurse, string? secondTargetId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => WerewolfEngine.WolfVoteBite(state, playerId, targetId, useAlphaCurse, secondTargetId));

    public Task<HubActionResult> WitchAct(string? healTargetId, string? poisonTargetId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => WerewolfEngine.WitchAct(state, playerId, healTargetId, poisonTargetId));

    public Task<HubActionResult> HunterShoot(string targetId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => WerewolfEngine.HunterShoot(state, playerId, targetId));

    public Task<HubActionResult> StartDayVoting() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => WerewolfEngine.StartDayVoting(state, playerId));

    public Task<HubActionResult> CastDayVote(string? targetPlayerId) =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => WerewolfEngine.CastDayVote(state, playerId, targetPlayerId));

    public Task<HubActionResult> RestartGame() =>
        _roomManager.ExecuteCommandAsync(
            Context.ConnectionId,
            (state, playerId) => WerewolfEngine.RestartGame(state, playerId));

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await _roomManager.DisconnectPlayerAsync(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}
