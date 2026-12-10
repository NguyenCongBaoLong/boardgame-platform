using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using BoardGame.Engine.Uno;

namespace BoardGame.Api.Persistence;

public sealed class InMemoryUnoSnapshotStore : IUnoSnapshotStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ConcurrentDictionary<string, string> _snapshots = new(StringComparer.OrdinalIgnoreCase);

    public string ProviderName => "InMemory";

    public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task SaveSnapshotAsync(UnoGameState state, CancellationToken cancellationToken = default)
    {
        _snapshots[state.RoomCode] = JsonSerializer.Serialize(state, SerializerOptions);
        return Task.CompletedTask;
    }

    public Task<UnoGameState?> LoadSnapshotAsync(string roomCode, CancellationToken cancellationToken = default)
    {
        if (!_snapshots.TryGetValue(roomCode, out var json)) return Task.FromResult<UnoGameState?>(null);
        return Task.FromResult(JsonSerializer.Deserialize<UnoGameState>(json, SerializerOptions));
    }

    public Task<int> PurgeOldSnapshotsAsync(TimeSpan maxAge, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);
}
