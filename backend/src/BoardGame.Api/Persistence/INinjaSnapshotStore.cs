using BoardGame.Engine.Ninja;

namespace BoardGame.Api.Persistence;

public interface INinjaSnapshotStore
{
    string ProviderName { get; }
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task SaveSnapshotAsync(NinjaGameState state, CancellationToken cancellationToken = default);
    Task<NinjaGameState?> LoadSnapshotAsync(string roomCode, CancellationToken cancellationToken = default);
    Task<int> PurgeOldSnapshotsAsync(TimeSpan maxAge, CancellationToken cancellationToken = default);
}
