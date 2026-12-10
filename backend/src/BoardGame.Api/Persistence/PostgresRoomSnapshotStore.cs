using System.Text.Json;
using System.Text.Json.Serialization;
using BoardGame.Engine.Models;
using Npgsql;

namespace BoardGame.Api.Persistence;

public sealed class PostgresRoomSnapshotStore : IRoomSnapshotStore, IAsyncDisposable, IDisposable
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly NpgsqlDataSource _dataSource;

    public PostgresRoomSnapshotStore(string databaseUrl)
    {
        var connectionString = NormalizeConnectionString(databaseUrl);
        _dataSource = NpgsqlDataSource.Create(connectionString);
    }

    public string ProviderName => "PostgreSQL";

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS room_snapshots (
                room_code VARCHAR(16) PRIMARY KEY,
                state_version INT NOT NULL,
                state_json JSONB NOT NULL,
                updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
            );
            """;

        await using var cmd = _dataSource.CreateCommand(sql);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task SaveSnapshotAsync(GameState state, CancellationToken cancellationToken = default)
    {
        var json = JsonSerializer.Serialize(state, SerializerOptions);

        const string sql = """
            INSERT INTO room_snapshots (room_code, state_version, state_json, updated_at)
            VALUES (@roomCode, @stateVersion, @stateJson::jsonb, NOW())
            ON CONFLICT (room_code) DO UPDATE
            SET state_version = EXCLUDED.state_version,
                state_json = EXCLUDED.state_json,
                updated_at = NOW()
            WHERE room_snapshots.state_version <= EXCLUDED.state_version;
            """;

        await using var cmd = _dataSource.CreateCommand(sql);
        cmd.Parameters.AddWithValue("roomCode", state.RoomCode);
        cmd.Parameters.AddWithValue("stateVersion", state.StateVersion);
        cmd.Parameters.AddWithValue("stateJson", json);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<GameState?> LoadSnapshotAsync(string roomCode, CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT state_json::text FROM room_snapshots WHERE room_code = @roomCode LIMIT 1;";

        await using var cmd = _dataSource.CreateCommand(sql);
        cmd.Parameters.AddWithValue("roomCode", roomCode.Trim().ToUpperInvariant());

        var result = await cmd.ExecuteScalarAsync(cancellationToken);
        if (result is not string json || string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        return JsonSerializer.Deserialize<GameState>(json, SerializerOptions);
    }

    public async Task<int> PurgeOldSnapshotsAsync(TimeSpan maxAge, CancellationToken cancellationToken = default)
    {
        const string sql = "DELETE FROM room_snapshots WHERE updated_at < @cutoff;";
        await using var cmd = _dataSource.CreateCommand(sql);
        cmd.Parameters.AddWithValue("cutoff", DateTimeOffset.UtcNow - maxAge);
        return await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public void Dispose() => _dataSource.Dispose();

    public ValueTask DisposeAsync() => _dataSource.DisposeAsync();

    private static string NormalizeConnectionString(string databaseUrl)
    {
        NpgsqlConnectionStringBuilder builder;

        if (databaseUrl.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
            databaseUrl.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            var uri = new Uri(databaseUrl);
            var userInfoParts = uri.UserInfo.Split(':', 2);
            builder = new NpgsqlConnectionStringBuilder
            {
                Host = uri.Host,
                Port = uri.Port > 0 ? uri.Port : 5432,
                Database = uri.AbsolutePath.TrimStart('/'),
                Username = userInfoParts.Length > 0 ? Uri.UnescapeDataString(userInfoParts[0]) : string.Empty,
                Password = userInfoParts.Length > 1 ? Uri.UnescapeDataString(userInfoParts[1]) : string.Empty,
            };
        }
        else
        {
            builder = new NpgsqlConnectionStringBuilder(databaseUrl);
        }

        // Supabase PgBouncer Transaction Pooler (port 6543) compatibility:
        // Disable auto-prepare and connection reset on close to avoid pooler errors.
        builder.MaxAutoPrepare = 0;
        builder.NoResetOnClose = true;
        builder.Pooling = true;

        var isLocalHost = string.Equals(builder.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(builder.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase);
        if (!isLocalHost && builder.SslMode == SslMode.Prefer)
        {
            builder.SslMode = SslMode.Require;
        }

        return builder.ConnectionString;
    }
}
