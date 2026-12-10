using BoardGame.Engine.Bang;

namespace BoardGame.Api.Persistence;

public interface IBangSnapshotStore
{
    string ProviderName { get; }
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task SaveSnapshotAsync(BangGameState state, CancellationToken cancellationToken = default);
    Task<BangGameState?> LoadSnapshotAsync(string roomCode, CancellationToken cancellationToken = default);
    Task<int> PurgeOldSnapshotsAsync(TimeSpan maxAge, CancellationToken cancellationToken = default);
}
