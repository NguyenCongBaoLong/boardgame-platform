using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using BoardGame.Engine.Models;

namespace BoardGame.Api.Persistence;

public sealed class InMemoryRoomSnapshotStore : IRoomSnapshotStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ConcurrentDictionary<string, string> _snapshots = new(StringComparer.OrdinalIgnoreCase);

    public string ProviderName => "InMemory";

    public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task SaveSnapshotAsync(GameState state, CancellationToken cancellationToken = default)
    {
        var json = JsonSerializer.Serialize(state, SerializerOptions);
        _snapshots[state.RoomCode] = json;
        return Task.CompletedTask;
    }

    public Task<GameState?> LoadSnapshotAsync(string roomCode, CancellationToken cancellationToken = default)
    {
        if (!_snapshots.TryGetValue(roomCode, out var json))
        {
            return Task.FromResult<GameState?>(null);
        }

        var state = JsonSerializer.Deserialize<GameState>(json, SerializerOptions);
        return Task.FromResult(state);
    }

    public Task<int> PurgeOldSnapshotsAsync(TimeSpan maxAge, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);
}
