using BoardGame.Engine.Models;

namespace BoardGame.Api.Persistence;

public interface IRoomSnapshotStore
{
    string ProviderName { get; }
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task SaveSnapshotAsync(GameState state, CancellationToken cancellationToken = default);
    Task<GameState?> LoadSnapshotAsync(string roomCode, CancellationToken cancellationToken = default);
    Task<int> PurgeOldSnapshotsAsync(TimeSpan maxAge, CancellationToken cancellationToken = default);
}
