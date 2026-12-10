using BoardGame.Api.Services;

namespace BoardGame.Api.Services;

public sealed class RoomCleanupBackgroundService : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan IdleRoomTimeout = TimeSpan.FromHours(2);

    private readonly RoomManager _roomManager;
    private readonly BangRoomManager _bangRoomManager;
    private readonly UnoRoomManager _unoRoomManager;
    private readonly NinjaRoomManager _ninjaRoomManager;
    private readonly ILogger<RoomCleanupBackgroundService> _logger;

    public RoomCleanupBackgroundService(
        RoomManager roomManager,
        BangRoomManager bangRoomManager,
        UnoRoomManager unoRoomManager,
        NinjaRoomManager ninjaRoomManager,
        ILogger<RoomCleanupBackgroundService> logger)
    {
        _roomManager = roomManager;
        _bangRoomManager = bangRoomManager;
        _unoRoomManager = unoRoomManager;
        _ninjaRoomManager = ninjaRoomManager;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(SweepInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var evictedEk = await _roomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken);
                var evictedBang = await _bangRoomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken);
                var evictedUno = await _unoRoomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken);
                var evictedNinja = await _ninjaRoomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken);
                var total = evictedEk + evictedBang + evictedUno + evictedNinja;
                if (total > 0)
                {
                    _logger.LogInformation("Evicted {Count} idle room(s) from memory.", total);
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
