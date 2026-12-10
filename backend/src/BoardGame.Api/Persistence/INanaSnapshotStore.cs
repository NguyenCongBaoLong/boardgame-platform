using BoardGame.Engine.Nana;

namespace BoardGame.Api.Persistence;

public interface INanaSnapshotStore
{
    string ProviderName { get; }
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task SaveSnapshotAsync(NanaGameState state, CancellationToken cancellationToken = default);
    Task<NanaGameState?> LoadSnapshotAsync(string roomCode, CancellationToken cancellationToken = default);
    Task<int> PurgeOldSnapshotsAsync(TimeSpan maxAge, CancellationToken cancellationToken = default);
}
