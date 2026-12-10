using BoardGame.Engine.Uno;

namespace BoardGame.Api.Persistence;

public interface IUnoSnapshotStore
{
    string ProviderName { get; }
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task SaveSnapshotAsync(UnoGameState state, CancellationToken cancellationToken = default);
    Task<UnoGameState?> LoadSnapshotAsync(string roomCode, CancellationToken cancellationToken = default);
    Task<int> PurgeOldSnapshotsAsync(TimeSpan maxAge, CancellationToken cancellationToken = default);
}
