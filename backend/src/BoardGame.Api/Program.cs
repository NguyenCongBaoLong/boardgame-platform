using System.Text.Json.Serialization;
using BoardGame.Api.Contracts;
using BoardGame.Api.Hubs;
using BoardGame.Api.Persistence;
using BoardGame.Api.Services;
using BoardGame.Engine;
using BoardGame.Engine.Bang;
using BoardGame.Engine.Nana;
using BoardGame.Engine.Ninja;
using BoardGame.Engine.Uno;

var builder = WebApplication.CreateBuilder(args);

var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port) &&
    string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

const string corsPolicyName = "AllowedOriginsPolicy";

var allowedOriginsRaw = builder.Configuration["ALLOWED_ORIGINS"]
    ?? Environment.GetEnvironmentVariable("ALLOWED_ORIGINS")
    ?? string.Empty;

var allowedOrigins = allowedOriginsRaw
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();

builder.Services.AddCors(options =>
{
    options.AddPolicy(corsPolicyName, policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy
                .WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
    });
});

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddSignalR(options =>
{
    // Allow up to 512 KB per SignalR message for 15-second voice note clips
    options.MaximumReceiveMessageSize = 512 * 1024;
}).AddJsonProtocol(options =>
{
    options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

var databaseUrl = builder.Configuration["DATABASE_URL"]
    ?? Environment.GetEnvironmentVariable("DATABASE_URL");

if (!string.IsNullOrWhiteSpace(databaseUrl))
{
    builder.Services.AddSingleton<IRoomSnapshotStore>(_ => new PostgresRoomSnapshotStore(databaseUrl));
    builder.Services.AddSingleton<IBangSnapshotStore>(_ => new PostgresBangSnapshotStore(databaseUrl));
    builder.Services.AddSingleton<IUnoSnapshotStore>(_ => new PostgresUnoSnapshotStore(databaseUrl));
    builder.Services.AddSingleton<INinjaSnapshotStore>(_ => new PostgresNinjaSnapshotStore(databaseUrl));
    builder.Services.AddSingleton<INanaSnapshotStore>(_ => new PostgresNanaSnapshotStore(databaseUrl));
}
else
{
    builder.Services.AddSingleton<IRoomSnapshotStore, InMemoryRoomSnapshotStore>();
    builder.Services.AddSingleton<IBangSnapshotStore, InMemoryBangSnapshotStore>();
    builder.Services.AddSingleton<IUnoSnapshotStore, InMemoryUnoSnapshotStore>();
    builder.Services.AddSingleton<INinjaSnapshotStore, InMemoryNinjaSnapshotStore>();
    builder.Services.AddSingleton<INanaSnapshotStore, InMemoryNanaSnapshotStore>();
}

builder.Services.AddSingleton<IRandomProvider, SystemRandomProvider>();
builder.Services.AddSingleton<ExplodingKittensEngine>();
builder.Services.AddSingleton<RoomManager>();
builder.Services.AddSingleton<BangEngine>();
builder.Services.AddSingleton<BangRoomManager>();
builder.Services.AddSingleton<UnoEngine>();
builder.Services.AddSingleton<UnoRoomManager>();
builder.Services.AddSingleton<NinjaEngine>();
builder.Services.AddSingleton<NinjaRoomManager>();
builder.Services.AddSingleton<NanaEngine>();
builder.Services.AddSingleton<NanaRoomManager>();
builder.Services.AddSingleton<AvalonRoomManager>();
builder.Services.AddSingleton<SplendorRoomManager>();
builder.Services.AddSingleton<SkullRoomManager>();
builder.Services.AddSingleton<SideEffectsRoomManager>();
builder.Services.AddSingleton<WerewolfRoomManager>();
builder.Services.AddSingleton<RaptorRoomManager>();
builder.Services.AddSingleton<SevenRoninRoomManager>();
builder.Services.AddSingleton<MrJackRoomManager>();
builder.Services.AddSingleton<CatanRoomManager>();
builder.Services.AddSingleton<PartyRoomManager>();
builder.Services.AddHostedService<RoomCleanupBackgroundService>();

var app = builder.Build();

var snapshotStore = app.Services.GetRequiredService<IRoomSnapshotStore>();
var bangSnapshotStore = app.Services.GetRequiredService<IBangSnapshotStore>();
var unoSnapshotStore = app.Services.GetRequiredService<IUnoSnapshotStore>();
var ninjaSnapshotStore = app.Services.GetRequiredService<INinjaSnapshotStore>();
var nanaSnapshotStore = app.Services.GetRequiredService<INanaSnapshotStore>();
try
{
    await snapshotStore.InitializeAsync();
    await bangSnapshotStore.InitializeAsync();
    await unoSnapshotStore.InitializeAsync();
    await ninjaSnapshotStore.InitializeAsync();
    await nanaSnapshotStore.InitializeAsync();
    app.Logger.LogInformation("Snapshot persistence initialized using provider: {Provider}", snapshotStore.ProviderName);
}
catch (Exception ex)
{
    app.Logger.LogError(ex, "Failed to initialize snapshot store ({Provider}).", snapshotStore.ProviderName);
    throw;
}

if (allowedOrigins.Length == 0)
{
    app.Logger.LogWarning("ALLOWED_ORIGINS is not configured. Cross-origin browser requests will be blocked by CORS.");
}

app.UseCors(corsPolicyName);

app.MapGet("/health", (IRoomSnapshotStore store) => Results.Ok(new
{
    status = "ok",
    service = "BoardGame.Api",
    games = new[] { EngineDescriptor.ExplodingKittens.GameCode, "bang", "uno", "ninja", "nana" },
    game = EngineDescriptor.ExplodingKittens.GameCode,
    storage = store.ProviderName,
    timestampUtc = DateTimeOffset.UtcNow
}));

app.MapPost("/api/rooms", async (CreateRoomRequest request, RoomManager roomManager, CancellationToken ct) =>
{
    var (auth, error) = await roomManager.CreateRoomAsync(request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapPost("/api/rooms/{roomCode}/join", async (
    string roomCode,
    JoinRoomRequest request,
    RoomManager roomManager,
    CancellationToken ct) =>
{
    var (auth, error) = await roomManager.JoinRoomAsync(roomCode, request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapHub<GameHub>("/hubs/game");

app.MapPost("/api/bang/rooms", async (CreateRoomRequest request, BangRoomManager roomManager, CancellationToken ct) =>
{
    var (auth, error) = await roomManager.CreateRoomAsync(request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapPost("/api/bang/rooms/{roomCode}/join", async (
    string roomCode,
    JoinRoomRequest request,
    BangRoomManager roomManager,
    CancellationToken ct) =>
{
    var (auth, error) = await roomManager.JoinRoomAsync(roomCode, request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapHub<BangHub>("/hubs/bang");

app.MapPost("/api/uno/rooms", async (CreateRoomRequest request, UnoRoomManager roomManager, CancellationToken ct) =>
{
    var (auth, error) = await roomManager.CreateRoomAsync(request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapPost("/api/uno/rooms/{roomCode}/join", async (
    string roomCode,
    JoinRoomRequest request,
    UnoRoomManager roomManager,
    CancellationToken ct) =>
{
    var (auth, error) = await roomManager.JoinRoomAsync(roomCode, request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapHub<UnoHub>("/hubs/uno");

app.MapPost("/api/ninja/rooms", async (CreateRoomRequest request, NinjaRoomManager roomManager, CancellationToken ct) =>
{
    var (auth, error) = await roomManager.CreateRoomAsync(request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapPost("/api/ninja/rooms/{roomCode}/join", async (
    string roomCode,
    JoinRoomRequest request,
    NinjaRoomManager roomManager,
    CancellationToken ct) =>
{
    var (auth, error) = await roomManager.JoinRoomAsync(roomCode, request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapHub<NinjaHub>("/hubs/ninja");

app.MapPost("/api/nana/rooms", async (CreateRoomRequest request, NanaRoomManager roomManager, CancellationToken ct) =>
{
    var (auth, error) = await roomManager.CreateRoomAsync(request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapPost("/api/nana/rooms/{roomCode}/join", async (
    string roomCode,
    JoinRoomRequest request,
    NanaRoomManager roomManager,
    CancellationToken ct) =>
{
    var (auth, error) = await roomManager.JoinRoomAsync(roomCode, request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapHub<NanaHub>("/hubs/nana");

app.MapPost("/api/avalon/rooms", async (CreateRoomRequest request, AvalonRoomManager roomManager, CancellationToken ct) =>
{
    var (auth, error) = await roomManager.CreateRoomAsync(request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapPost("/api/avalon/rooms/{roomCode}/join", async (
    string roomCode,
    JoinRoomRequest request,
    AvalonRoomManager roomManager,
    CancellationToken ct) =>
{
    var (auth, error) = await roomManager.JoinRoomAsync(roomCode, request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapHub<AvalonHub>("/hubs/avalon");

app.MapPost("/api/splendor/rooms", async (CreateRoomRequest request, SplendorRoomManager roomManager, CancellationToken ct) =>
{
    var (auth, error) = await roomManager.CreateRoomAsync(request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapPost("/api/splendor/rooms/{roomCode}/join", async (
    string roomCode,
    JoinRoomRequest request,
    SplendorRoomManager roomManager,
    CancellationToken ct) =>
{
    var (auth, error) = await roomManager.JoinRoomAsync(roomCode, request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapHub<SplendorHub>("/hubs/splendor");

app.MapPost("/api/skull/rooms", async (CreateRoomRequest request, SkullRoomManager roomManager, CancellationToken ct) =>
{
    var (auth, error) = await roomManager.CreateRoomAsync(request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapPost("/api/skull/rooms/{roomCode}/join", async (
    string roomCode,
    JoinRoomRequest request,
    SkullRoomManager roomManager,
    CancellationToken ct) =>
{
    var (auth, error) = await roomManager.JoinRoomAsync(roomCode, request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapHub<SkullHub>("/hubs/skull");

app.MapPost("/api/side-effects/rooms", async (CreateRoomRequest request, SideEffectsRoomManager roomManager, CancellationToken ct) =>
{
    var (auth, error) = await roomManager.CreateRoomAsync(request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapPost("/api/side-effects/rooms/{roomCode}/join", async (
    string roomCode,
    JoinRoomRequest request,
    SideEffectsRoomManager roomManager,
    CancellationToken ct) =>
{
    var (auth, error) = await roomManager.JoinRoomAsync(roomCode, request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapHub<SideEffectsHub>("/hubs/side-effects");
app.MapHub<WerewolfHub>("/hubs/werewolf");
app.MapHub<RaptorHub>("/hubs/raptor");
app.MapHub<SevenRoninHub>("/hubs/seven-ronin");
app.MapHub<MrJackHub>("/hubs/mr-jack");
app.MapHub<CatanHub>("/hubs/catan");

app.MapPost("/api/party/rooms", async (CreateRoomRequest request, PartyRoomManager partyManager) =>
{
    var (auth, error) = await partyManager.CreateRoomAsync(request.DisplayName);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapPost("/api/party/rooms/{roomCode}/join", async (
    string roomCode,
    JoinRoomRequest request,
    PartyRoomManager partyManager,
    CancellationToken ct) =>
{
    var (auth, error) = await partyManager.JoinRoomAsync(roomCode, request.DisplayName, ct);
    return error is not null
        ? Results.BadRequest(new { error })
        : Results.Ok(auth);
});

app.MapPost("/api/party/rooms/{roomCode}/leave", async (
    string roomCode,
    LeavePartyRequest request,
    PartyRoomManager partyManager) =>
{
    var ok = await partyManager.LeaveMemberByTokenAsync(roomCode, request.MemberId, request.ReconnectToken);
    return ok ? Results.Ok(new { ok = true }) : Results.BadRequest(new { error = "Phiên rời phòng không hợp lệ." });
});

app.MapHub<PartyHub>("/hubs/party");
app.MapHub<RoomCommHub>("/hubs/comm");

app.Run();

public sealed record LeavePartyRequest(string MemberId, string ReconnectToken);
