using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;

namespace BoardGame.Api.Hubs;

public sealed record ChatMessageDto(
    string Id,
    string SenderPlayerId,
    string SenderName,
    string Kind, // "text" or "voice"
    string? Text,
    string? AudioDataUrl,
    double? DurationSec,
    DateTimeOffset TimestampUtc);

public sealed record VoicePeerDto(
    string ConnectionId,
    string PlayerId,
    string DisplayName,
    bool IsMuted);

public sealed record CommJoinResult(
    bool Ok,
    IReadOnlyList<ChatMessageDto> RecentMessages,
    IReadOnlyList<VoicePeerDto> VoicePeers,
    string? Error = null);

public sealed class RoomCommHub : Hub
{
    private const int MaxMessagesPerRoom = 60;
    private const int MaxTextLength = 300;
    private const int MaxAudioDataUrlLength = 420_000; // ~15s webm/mp4 base64

    private sealed class RoomCommState
    {
        public object Sync { get; } = new();
        public List<ChatMessageDto> Messages { get; } = [];
        public Dictionary<string, VoicePeerDto> VoicePeers { get; } = [];
        public HashSet<string> Connections { get; } = [];
    }

    private sealed record ConnectionMeta(string RoomKey, string PlayerId, string DisplayName);

    private static readonly ConcurrentDictionary<string, RoomCommState> Rooms = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, ConnectionMeta> Connections = new();

    public async Task<CommJoinResult> JoinCommRoom(string roomKey, string playerId, string displayName)
    {
        var normalizedKey = (roomKey ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalizedKey))
        {
            return new CommJoinResult(false, [], [], "Mã phòng chat không hợp lệ.");
        }

        // Leave previous room if any
        await LeaveCurrentRoomInternalAsync();

        var safeName = (displayName ?? "Người chơi").Trim();
        if (safeName.Length > 24) safeName = safeName[..24];

        var state = Rooms.GetOrAdd(normalizedKey, _ => new RoomCommState());
        List<ChatMessageDto> recent;
        List<VoicePeerDto> peers;

        lock (state.Sync)
        {
            state.Connections.Add(Context.ConnectionId);
            recent = state.Messages.ToList();
            peers = state.VoicePeers.Values.ToList();
        }

        Connections[Context.ConnectionId] = new ConnectionMeta(normalizedKey, playerId, safeName);
        await Groups.AddToGroupAsync(Context.ConnectionId, normalizedKey);

        return new CommJoinResult(true, recent, peers);
    }

    public async Task SendTextMessage(string text)
    {
        if (!Connections.TryGetValue(Context.ConnectionId, out var meta)) return;
        if (!Rooms.TryGetValue(meta.RoomKey, out var state)) return;

        var trimmed = (text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed)) return;
        if (trimmed.Length > MaxTextLength) trimmed = trimmed[..MaxTextLength];

        var msg = new ChatMessageDto(
            Guid.NewGuid().ToString("N")[..10],
            meta.PlayerId,
            meta.DisplayName,
            "text",
            trimmed,
            null,
            null,
            DateTimeOffset.UtcNow);

        AppendMessage(state, msg);
        await Clients.Group(meta.RoomKey).SendAsync("ChatMessageReceived", msg);
    }

    public async Task SendVoiceMessage(string audioDataUrl, double durationSec)
    {
        if (!Connections.TryGetValue(Context.ConnectionId, out var meta)) return;
        if (!Rooms.TryGetValue(meta.RoomKey, out var state)) return;

        if (string.IsNullOrWhiteSpace(audioDataUrl) ||
            !audioDataUrl.StartsWith("data:audio/", StringComparison.OrdinalIgnoreCase) ||
            audioDataUrl.Length > MaxAudioDataUrlLength)
        {
            return;
        }

        var clampedDuration = Math.Clamp(durationSec, 0.5, 16.0);
        var msg = new ChatMessageDto(
            Guid.NewGuid().ToString("N")[..10],
            meta.PlayerId,
            meta.DisplayName,
            "voice",
            null,
            audioDataUrl,
            Math.Round(clampedDuration, 1),
            DateTimeOffset.UtcNow);

        AppendMessage(state, msg);
        await Clients.Group(meta.RoomKey).SendAsync("ChatMessageReceived", msg);
    }

    public async Task<IReadOnlyList<VoicePeerDto>> JoinVoice()
    {
        if (!Connections.TryGetValue(Context.ConnectionId, out var meta)) return [];
        if (!Rooms.TryGetValue(meta.RoomKey, out var state)) return [];

        var peer = new VoicePeerDto(Context.ConnectionId, meta.PlayerId, meta.DisplayName, false);
        List<VoicePeerDto> existingPeers;

        lock (state.Sync)
        {
            existingPeers = state.VoicePeers.Values
                .Where(p => p.ConnectionId != Context.ConnectionId)
                .ToList();
            state.VoicePeers[Context.ConnectionId] = peer;
        }

        await Clients.GroupExcept(meta.RoomKey, Context.ConnectionId).SendAsync("VoicePeerJoined", peer);
        return existingPeers;
    }

    public async Task LeaveVoice()
    {
        if (!Connections.TryGetValue(Context.ConnectionId, out var meta)) return;
        if (!Rooms.TryGetValue(meta.RoomKey, out var state)) return;

        bool removed;
        lock (state.Sync)
        {
            removed = state.VoicePeers.Remove(Context.ConnectionId);
        }

        if (removed)
        {
            await Clients.GroupExcept(meta.RoomKey, Context.ConnectionId)
                .SendAsync("VoicePeerLeft", Context.ConnectionId);
        }
    }

    public async Task SetVoiceMuted(bool isMuted)
    {
        if (!Connections.TryGetValue(Context.ConnectionId, out var meta)) return;
        if (!Rooms.TryGetValue(meta.RoomKey, out var state)) return;

        VoicePeerDto? updated = null;
        lock (state.Sync)
        {
            if (state.VoicePeers.TryGetValue(Context.ConnectionId, out var existing))
            {
                updated = existing with { IsMuted = isMuted };
                state.VoicePeers[Context.ConnectionId] = updated;
            }
        }

        if (updated is not null)
        {
            await Clients.Group(meta.RoomKey).SendAsync("VoicePeerUpdated", updated);
        }
    }

    public Task SendVoiceChunk(string audioBase64, int sampleRate)
    {
        if (!Connections.TryGetValue(Context.ConnectionId, out var meta)) return Task.CompletedTask;
        if (string.IsNullOrEmpty(audioBase64) || audioBase64.Length > 24_000) return Task.CompletedTask;
        var safeRate = Math.Clamp(sampleRate, 8000, 24000);
        return Clients.GroupExcept(meta.RoomKey, Context.ConnectionId)
            .SendAsync("VoiceChunkReceived", Context.ConnectionId, audioBase64, safeRate);
    }

    public Task SendWebRtcOffer(string targetConnectionId, string sdp)
    {
        if (!Connections.TryGetValue(Context.ConnectionId, out var meta)) return Task.CompletedTask;
        return Clients.Client(targetConnectionId)
            .SendAsync("WebRtcOfferReceived", Context.ConnectionId, meta.PlayerId, meta.DisplayName, sdp);
    }

    public Task SendWebRtcAnswer(string targetConnectionId, string sdp)
    {
        if (!Connections.ContainsKey(Context.ConnectionId)) return Task.CompletedTask;
        return Clients.Client(targetConnectionId)
            .SendAsync("WebRtcAnswerReceived", Context.ConnectionId, sdp);
    }

    public Task SendWebRtcIceCandidate(string targetConnectionId, string candidateJson)
    {
        if (!Connections.ContainsKey(Context.ConnectionId)) return Task.CompletedTask;
        return Clients.Client(targetConnectionId)
            .SendAsync("WebRtcIceCandidateReceived", Context.ConnectionId, candidateJson);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await LeaveCurrentRoomInternalAsync();
        await base.OnDisconnectedAsync(exception);
    }

    private async Task LeaveCurrentRoomInternalAsync()
    {
        if (!Connections.TryRemove(Context.ConnectionId, out var meta)) return;
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, meta.RoomKey);

        if (!Rooms.TryGetValue(meta.RoomKey, out var state)) return;

        bool wasInVoice;
        bool isEmpty;
        lock (state.Sync)
        {
            state.Connections.Remove(Context.ConnectionId);
            wasInVoice = state.VoicePeers.Remove(Context.ConnectionId);
            isEmpty = state.Connections.Count == 0;
        }

        if (wasInVoice)
        {
            await Clients.Group(meta.RoomKey).SendAsync("VoicePeerLeft", Context.ConnectionId);
        }

        if (isEmpty)
        {
            Rooms.TryRemove(meta.RoomKey, out _);
        }
    }

    private static void AppendMessage(RoomCommState state, ChatMessageDto msg)
    {
        lock (state.Sync)
        {
            state.Messages.Add(msg);
            if (state.Messages.Count > MaxMessagesPerRoom)
            {
                state.Messages.RemoveRange(0, state.Messages.Count - MaxMessagesPerRoom);
            }
        }
    }
}
