using BoardGame.Api.Persistence;

namespace BoardGame.Api.Services;

public sealed class RoomCleanupBackgroundService : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan IdleRoomTimeout = TimeSpan.FromHours(2);
    private static readonly TimeSpan SnapshotRetention = TimeSpan.FromDays(7);
    private const int DbPurgeEveryNTicks = 24; // Every 6 hours

    private readonly RoomManager _roomManager;
    private readonly BangRoomManager _bangRoomManager;
    private readonly UnoRoomManager _unoRoomManager;
    private readonly NinjaRoomManager _ninjaRoomManager;
    private readonly NanaRoomManager _nanaRoomManager;
    private readonly PartyRoomManager _partyRoomManager;
    private readonly AvalonRoomManager _avalonRoomManager;
    private readonly SplendorRoomManager _splendorRoomManager;
    private readonly SkullRoomManager _skullRoomManager;
    private readonly SideEffectsRoomManager _sideEffectsRoomManager;
    private readonly RaptorRoomManager _raptorRoomManager;
    private readonly SevenRoninRoomManager _sevenRoninRoomManager;
    private readonly MrJackRoomManager _mrJackRoomManager;
    private readonly CatanRoomManager _catanRoomManager;
    private readonly IRoomSnapshotStore _ekStore;
    private readonly IBangSnapshotStore _bangStore;
    private readonly IUnoSnapshotStore _unoStore;
    private readonly INinjaSnapshotStore _ninjaStore;
    private readonly INanaSnapshotStore _nanaStore;
    private readonly ILogger<RoomCleanupBackgroundService> _logger;

    public RoomCleanupBackgroundService(
        RoomManager roomManager,
        BangRoomManager bangRoomManager,
        UnoRoomManager unoRoomManager,
        NinjaRoomManager ninjaRoomManager,
        NanaRoomManager nanaRoomManager,
        PartyRoomManager partyRoomManager,
        AvalonRoomManager avalonRoomManager,
        SplendorRoomManager splendorRoomManager,
        SkullRoomManager skullRoomManager,
        SideEffectsRoomManager sideEffectsRoomManager,
        RaptorRoomManager raptorRoomManager,
        SevenRoninRoomManager sevenRoninRoomManager,
        MrJackRoomManager mrJackRoomManager,
        CatanRoomManager catanRoomManager,
        IRoomSnapshotStore ekStore,
        IBangSnapshotStore bangStore,
        IUnoSnapshotStore unoStore,
        INinjaSnapshotStore ninjaStore,
        INanaSnapshotStore nanaStore,
        ILogger<RoomCleanupBackgroundService> logger)
    {
        _roomManager = roomManager;
        _bangRoomManager = bangRoomManager;
        _unoRoomManager = unoRoomManager;
        _ninjaRoomManager = ninjaRoomManager;
        _nanaRoomManager = nanaRoomManager;
        _partyRoomManager = partyRoomManager;
        _avalonRoomManager = avalonRoomManager;
        _splendorRoomManager = splendorRoomManager;
        _skullRoomManager = skullRoomManager;
        _sideEffectsRoomManager = sideEffectsRoomManager;
        _raptorRoomManager = raptorRoomManager;
        _sevenRoninRoomManager = sevenRoninRoomManager;
        _mrJackRoomManager = mrJackRoomManager;
        _catanRoomManager = catanRoomManager;
        _ekStore = ekStore;
        _bangStore = bangStore;
        _unoStore = unoStore;
        _ninjaStore = ninjaStore;
        _nanaStore = nanaStore;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RunSnapshotPurgeAsync(stoppingToken);

        var tickCount = 0;
        using var timer = new PeriodicTimer(SweepInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            tickCount++;
            try
            {
                var evictedEk = await _roomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken);
                var evictedBang = await _bangRoomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken);
                var evictedUno = await _unoRoomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken);
                var evictedNinja = await _ninjaRoomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken);
                var evictedNana = await _nanaRoomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken);
                var evictedOthers =
                    await _partyRoomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken) +
                    await _avalonRoomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken) +
                    await _splendorRoomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken) +
                    await _skullRoomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken) +
                    await _sideEffectsRoomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken) +
                    await _raptorRoomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken) +
                    await _sevenRoninRoomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken) +
                    await _mrJackRoomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken) +
                    await _catanRoomManager.EvictIdleRoomsAsync(IdleRoomTimeout, stoppingToken);
                var total = evictedEk + evictedBang + evictedUno + evictedNinja + evictedNana + evictedOthers;
                if (total > 0)
                {
                    _logger.LogInformation("Evicted {Count} idle room(s) from memory.", total);
                }

                if (tickCount % DbPurgeEveryNTicks == 0)
                {
                    await RunSnapshotPurgeAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during room cleanup sweep.");
            }
        }
    }

    private async Task RunSnapshotPurgeAsync(CancellationToken ct)
    {
        try
        {
            var purged =
                await _ekStore.PurgeOldSnapshotsAsync(SnapshotRetention, ct) +
                await _bangStore.PurgeOldSnapshotsAsync(SnapshotRetention, ct) +
                await _unoStore.PurgeOldSnapshotsAsync(SnapshotRetention, ct) +
                await _ninjaStore.PurgeOldSnapshotsAsync(SnapshotRetention, ct) +
                await _nanaStore.PurgeOldSnapshotsAsync(SnapshotRetention, ct);

            if (purged > 0)
            {
                _logger.LogInformation("Purged {Count} expired room snapshot(s) older than {Days} days.", purged, SnapshotRetention.TotalDays);
            }
        }
        catch (OperationCanceledException)
        {
            // Ignore shutdown
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to purge expired room snapshots.");
        }
    }
}
