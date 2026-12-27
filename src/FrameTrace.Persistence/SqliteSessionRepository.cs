using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FrameTrace.Domain;
using Microsoft.Data.Sqlite;

namespace FrameTrace.Persistence;

/// <summary>
/// SQLite persistence for capture sessions and AI conversation history. Sessions are stored as a JSON payload
/// plus indexed summary columns for fast search and sorting. All writes use transactions.
/// </summary>
public sealed class SqliteSessionRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _connectionString;

    public string DatabasePath { get; }

    public SqliteSessionRepository(string? dataDirectory = null)
    {
        string dir = string.IsNullOrWhiteSpace(dataDirectory) ? JsonSettingsStore.DefaultDataDirectory : dataDirectory!;
        Directory.CreateDirectory(dir);
        DatabasePath = Path.Combine(dir, "frametrace.db");
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            ForeignKeys = true,
        }.ToString();
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode = WAL;
            CREATE TABLE IF NOT EXISTS sessions (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                game_name TEXT NOT NULL,
                process_name TEXT NOT NULL,
                process_id INTEGER NOT NULL,
                started_at TEXT NOT NULL,
                ended_at TEXT NOT NULL,
                duration_seconds REAL NOT NULL,
                mode INTEGER NOT NULL,
                is_synthetic INTEGER NOT NULL,
                notes TEXT NOT NULL,
                avg_fps REAL NOT NULL,
                one_percent_low REAL NOT NULL,
                stutter_count INTEGER NOT NULL,
                status INTEGER NOT NULL,
                payload TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_sessions_started ON sessions(started_at);
            CREATE TABLE IF NOT EXISTS ai_messages (
                id TEXT PRIMARY KEY,
                session_id TEXT NULL,
                role INTEGER NOT NULL,
                content TEXT NOT NULL,
                created_at TEXT NOT NULL,
                provider TEXT NOT NULL,
                model TEXT NOT NULL,
                is_remote INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_ai_session ON ai_messages(session_id);
            """;
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task SaveSessionAsync(CaptureSession session, CancellationToken ct = default)
    {
        string payload = JsonSerializer.Serialize(session, JsonOptions);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO sessions (id, name, game_name, process_name, process_id, started_at, ended_at, duration_seconds, mode, is_synthetic, notes, avg_fps, one_percent_low, stutter_count, status, payload)
            VALUES ($id, $name, $game, $proc, $pid, $started, $ended, $dur, $mode, $syn, $notes, $fps, $low, $stut, $status, $payload)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name, game_name = excluded.game_name, process_name = excluded.process_name,
                process_id = excluded.process_id, started_at = excluded.started_at, ended_at = excluded.ended_at,
                duration_seconds = excluded.duration_seconds, mode = excluded.mode, is_synthetic = excluded.is_synthetic,
                notes = excluded.notes, avg_fps = excluded.avg_fps, one_percent_low = excluded.one_percent_low,
                stutter_count = excluded.stutter_count, status = excluded.status, payload = excluded.payload;
            """;
        cmd.Parameters.AddWithValue("$id", session.Id.ToString());
        cmd.Parameters.AddWithValue("$name", session.Name);
        cmd.Parameters.AddWithValue("$game", session.GameName);
        cmd.Parameters.AddWithValue("$proc", session.ProcessName);
        cmd.Parameters.AddWithValue("$pid", session.ProcessId);
        cmd.Parameters.AddWithValue("$started", session.StartedAt.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$ended", session.EndedAt.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$dur", session.DurationSeconds);
        cmd.Parameters.AddWithValue("$mode", (int)session.Mode);
        cmd.Parameters.AddWithValue("$syn", session.IsSynthetic ? 1 : 0);
        cmd.Parameters.AddWithValue("$notes", session.Notes ?? "");
        cmd.Parameters.AddWithValue("$fps", session.FrameStats.AverageFps);
        cmd.Parameters.AddWithValue("$low", session.FrameStats.OnePercentLowFps);
        cmd.Parameters.AddWithValue("$stut", session.FrameStats.StutterEventCount);
        cmd.Parameters.AddWithValue("$status", (int)session.Report.Status);
        cmd.Parameters.AddWithValue("$payload", payload);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task<CaptureSession?> GetSessionAsync(Guid id, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT payload FROM sessions WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        var result = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        if (result is not string payload) return null;
        return JsonSerializer.Deserialize<CaptureSession>(payload, JsonOptions);
    }

    public async Task<List<CaptureSession>> ListSessionsAsync(string? search = null, string sort = "date_desc", CancellationToken ct = default)
    {
        string orderBy = sort switch
        {
            "date_asc" => "started_at ASC",
            "name" => "name COLLATE NOCASE ASC",
            "fps_desc" => "avg_fps DESC",
            "fps_asc" => "avg_fps ASC",
            "stutters_desc" => "stutter_count DESC",
            _ => "started_at DESC",
        };
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        if (string.IsNullOrWhiteSpace(search))
        {
            cmd.CommandText = $"SELECT payload FROM sessions ORDER BY {orderBy};";
        }
        else
        {
            cmd.CommandText = $"SELECT payload FROM sessions WHERE name LIKE $q OR game_name LIKE $q OR process_name LIKE $q OR notes LIKE $q ORDER BY {orderBy};";
            cmd.Parameters.AddWithValue("$q", "%" + search.Trim() + "%");
        }
        var list = new List<CaptureSession>();
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            try
            {
                var s = JsonSerializer.Deserialize<CaptureSession>(reader.GetString(0), JsonOptions);
                if (s != null) list.Add(s);
            }
            catch { /* skip corrupt row */ }
        }
        return list;
    }

    public async Task DeleteSessionAsync(Guid id, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM sessions WHERE id = $id; DELETE FROM ai_messages WHERE session_id = $id;";
            cmd.Parameters.AddWithValue("$id", id.ToString());
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task UpdateNotesAsync(Guid id, string notes, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(id, ct).ConfigureAwait(false);
        if (session == null) return;
        await SaveSessionAsync(session with { Notes = notes ?? "" }, ct).ConfigureAwait(false);
    }

    public async Task<int> CountAsync(CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM sessions;";
        var result = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        return Convert.ToInt32(result, CultureInfo.InvariantCulture);
    }

    public async Task SaveAiMessageAsync(AiMessage message, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO ai_messages (id, session_id, role, content, created_at, provider, model, is_remote)
            VALUES ($id, $sid, $role, $content, $created, $provider, $model, $remote);
            """;
        cmd.Parameters.AddWithValue("$id", message.Id.ToString());
        cmd.Parameters.AddWithValue("$sid", (object?)message.SessionId?.ToString() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$role", (int)message.Role);
        cmd.Parameters.AddWithValue("$content", message.Content);
        cmd.Parameters.AddWithValue("$created", message.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$provider", message.Provider ?? "");
        cmd.Parameters.AddWithValue("$model", message.Model ?? "");
        cmd.Parameters.AddWithValue("$remote", message.IsRemote ? 1 : 0);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task<List<AiMessage>> GetAiMessagesAsync(Guid? sessionId = null, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sessionId.HasValue
            ? "SELECT id, session_id, role, content, created_at, provider, model, is_remote FROM ai_messages WHERE session_id = $sid ORDER BY created_at ASC;"
            : "SELECT id, session_id, role, content, created_at, provider, model, is_remote FROM ai_messages ORDER BY created_at ASC;";
        if (sessionId.HasValue) cmd.Parameters.AddWithValue("$sid", sessionId.Value.ToString());
        var list = new List<AiMessage>();
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new AiMessage
            {
                Id = Guid.Parse(reader.GetString(0)),
                SessionId = reader.IsDBNull(1) ? null : Guid.Parse(reader.GetString(1)),
                Role = (AiRole)reader.GetInt32(2),
                Content = reader.GetString(3),
                CreatedAt = DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                Provider = reader.GetString(5),
                Model = reader.GetString(6),
                IsRemote = reader.GetInt32(7) != 0,
            });
        }
        return list;
    }

    public async Task DeleteAiMessagesAsync(Guid? sessionId = null, CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sessionId.HasValue ? "DELETE FROM ai_messages WHERE session_id = $sid;" : "DELETE FROM ai_messages;";
        if (sessionId.HasValue) cmd.Parameters.AddWithValue("$sid", sessionId.Value.ToString());
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task DeleteAllAsync(CancellationToken ct = default)
    {
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM sessions; DELETE FROM ai_messages;";
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }
}
