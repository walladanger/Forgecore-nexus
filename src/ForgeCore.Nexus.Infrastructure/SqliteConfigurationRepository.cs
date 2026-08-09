using System.Globalization;
using System.Reflection;
using System.Text.Json;
using ForgeCore.Nexus.Contracts;
using Microsoft.Data.Sqlite;

namespace ForgeCore.Nexus.Infrastructure;

public sealed class SqliteConfigurationRepository :
    IConfigurationAuditStore,
    IConfigurationProfileStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly string _connectionString;

    public SqliteConfigurationRepository(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        var fullPath = Path.GetFullPath(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        var resourceName = typeof(SqliteConfigurationRepository).Assembly
            .GetManifestResourceNames()
            .Single(name => name.EndsWith("002_configuration.sql", StringComparison.Ordinal));
        await using var stream = typeof(SqliteConfigurationRepository).Assembly
            .GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("Configuration SQLite migration is missing.");
        using var reader = new StreamReader(stream);
        var migration = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);

        await using var command = connection.CreateCommand();
        command.CommandText = migration;
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task AppendAsync(
        ConfigurationAuditEvent auditEvent,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO configuration_audit(
                id, change_set_id, adapter_id, stage, state, message, occurred_utc)
            VALUES (
                $id, $changeSetId, $adapterId, $stage, $state, $message, $occurredUtc);
            """;
        command.Parameters.AddWithValue("$id", auditEvent.Id.ToString("D"));
        command.Parameters.AddWithValue("$changeSetId", auditEvent.ChangeSetId.ToString("D"));
        command.Parameters.AddWithValue("$adapterId", auditEvent.AdapterId);
        command.Parameters.AddWithValue("$stage", (int)auditEvent.Stage);
        command.Parameters.AddWithValue("$state", (int)auditEvent.State);
        command.Parameters.AddWithValue("$message", auditEvent.Message);
        command.Parameters.AddWithValue(
            "$occurredUtc",
            auditEvent.OccurredAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ConfigurationAuditEvent>> ReadAsync(
        Guid changeSetId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, change_set_id, adapter_id, stage, state, message, occurred_utc
            FROM configuration_audit
            WHERE change_set_id = $changeSetId
            ORDER BY occurred_utc, rowid;
            """;
        command.Parameters.AddWithValue("$changeSetId", changeSetId.ToString("D"));

        var events = new List<ConfigurationAuditEvent>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            events.Add(new ConfigurationAuditEvent(
                Guid.Parse(reader.GetString(0)),
                Guid.Parse(reader.GetString(1)),
                reader.GetString(2),
                (ConfigurationTransactionStage)reader.GetInt32(3),
                (ConfigurationChangeState)reader.GetInt32(4),
                reader.GetString(5),
                DateTimeOffset.Parse(
                    reader.GetString(6),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind)));
        }

        return events;
    }

    public async Task SaveAsync(
        ConfigurationProfile profile,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentException.ThrowIfNullOrWhiteSpace(profile.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(profile.AdapterId);
        if (profile.Id == Guid.Empty)
        {
            throw new ArgumentException("Profile identifier cannot be empty.", nameof(profile));
        }

        if (profile.Settings.Any(pair =>
                LooksSensitive(pair.Key) || LooksLikeSecretValue(pair.Value)))
        {
            throw new InvalidOperationException(
                "Configuration profiles cannot contain credential or secret settings.");
        }

        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO configuration_profiles(
                id, name, adapter_id, settings_json, created_utc, updated_utc)
            VALUES (
                $id, $name, $adapterId, $settingsJson, $createdUtc, $updatedUtc)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                adapter_id = excluded.adapter_id,
                settings_json = excluded.settings_json,
                updated_utc = excluded.updated_utc;
            """;
        command.Parameters.AddWithValue("$id", profile.Id.ToString("D"));
        command.Parameters.AddWithValue("$name", profile.Name);
        command.Parameters.AddWithValue("$adapterId", profile.AdapterId);
        command.Parameters.AddWithValue("$settingsJson", JsonSerializer.Serialize(profile.Settings, JsonOptions));
        command.Parameters.AddWithValue(
            "$createdUtc",
            profile.CreatedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue(
            "$updatedUtc",
            profile.UpdatedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<ConfigurationProfile?> GetAsync(
        Guid profileId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, name, adapter_id, settings_json, created_utc, updated_utc
            FROM configuration_profiles
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", profileId.ToString("D"));

        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false)
            ? ReadProfile(reader)
            : null;
    }

    public async Task<IReadOnlyList<ConfigurationProfile>> ListAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, name, adapter_id, settings_json, created_utc, updated_utc
            FROM configuration_profiles
            ORDER BY name COLLATE NOCASE, id;
            """;

        var profiles = new List<ConfigurationProfile>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            profiles.Add(ReadProfile(reader));
        }

        return profiles;
    }

    public async Task<bool> DeleteAsync(
        Guid profileId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM configuration_profiles WHERE id = $id;";
        command.Parameters.AddWithValue("$id", profileId.ToString("D"));
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        return connection;
    }

    private static ConfigurationProfile ReadProfile(SqliteDataReader reader)
    {
        var settings = JsonSerializer.Deserialize<Dictionary<string, string>>(
            reader.GetString(3),
            JsonOptions) ?? [];
        return new ConfigurationProfile(
            Guid.Parse(reader.GetString(0)),
            reader.GetString(1),
            reader.GetString(2),
            settings,
            DateTimeOffset.Parse(
                reader.GetString(4),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind),
            DateTimeOffset.Parse(
                reader.GetString(5),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind));
    }

    private static bool LooksSensitive(string key) =>
        key.Contains("password", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("secret", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("token", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("api-key", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("api_key", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("private-key", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("private_key", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("credential", StringComparison.OrdinalIgnoreCase);

    private static bool LooksLikeSecretValue(string value) =>
        value.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("sk-", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("ghp_", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("github_pat_", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("-----BEGIN PRIVATE KEY-----", StringComparison.OrdinalIgnoreCase);
}
