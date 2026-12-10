using BoardGame.Api.Services;

namespace BoardGame.Api.Services;

public sealed class RoomCleanupBackgroundService : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan IdleRoomTimeout = TimeSpan.FromHours(2);

    private readonly RoomManager _roomManager;
    private readonly ILogger<RoomCleanupBackgroundService> _logger;

    public RoomCleanupBackgroundService(
        RoomManager roomManager,
        ILogger<RoomCleanupBackgroundService> logger)
    {
        _roomManager = roomManager;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(SweepInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var evicted = await _roomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken);
                if (evicted > 0)
                {
                    _logger.LogInformation("Evicted {Count} idle room(s) from memory.", evicted);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during idle room memory cleanup.");
            }
        }
    }
}
