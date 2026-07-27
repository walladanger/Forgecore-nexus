using System.Globalization;
using System.Reflection;
using ForgeCore.Nexus.Contracts;
using Microsoft.Data.Sqlite;

namespace ForgeCore.Nexus.Infrastructure;

public sealed class SqliteTelemetryRepository
{
    private readonly string _connectionString;

    public SqliteTelemetryRepository(string databasePath)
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
        var resourceName = typeof(SqliteTelemetryRepository).Assembly
            .GetManifestResourceNames()
            .Single(name => name.EndsWith("001_initial.sql", StringComparison.Ordinal));
        await using var stream = typeof(SqliteTelemetryRepository).Assembly
            .GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("Initial SQLite migration is missing.");
        using var reader = new StreamReader(stream);
        var migration = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);

        await using var command = connection.CreateCommand();
        command.CommandText = migration;
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task UpsertCatalogAsync(
        IEnumerable<DeviceIdentity> devices,
        IEnumerable<MetricDescriptor> descriptors,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = connection.BeginTransaction();

        foreach (var device in devices)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO devices(id, stable_id, display_name, vendor)
                VALUES ($id, $stableId, $displayName, $vendor)
                ON CONFLICT(id) DO UPDATE SET
                    stable_id = excluded.stable_id,
                    display_name = excluded.display_name,
                    vendor = excluded.vendor;
                """;
            command.Parameters.AddWithValue("$id", device.Id.ToString("D"));
            command.Parameters.AddWithValue("$stableId", device.StableId);
            command.Parameters.AddWithValue("$displayName", device.DisplayName);
            command.Parameters.AddWithValue("$vendor", device.Vendor);
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        foreach (var descriptor in descriptors)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO metric_descriptors(id, metric_key, display_name, unit, minimum, maximum)
                VALUES ($id, $key, $displayName, $unit, $minimum, $maximum)
                ON CONFLICT(id) DO UPDATE SET
                    metric_key = excluded.metric_key,
                    display_name = excluded.display_name,
                    unit = excluded.unit,
                    minimum = excluded.minimum,
                    maximum = excluded.maximum;
                """;
            command.Parameters.AddWithValue("$id", descriptor.Id.ToString("D"));
            command.Parameters.AddWithValue("$key", descriptor.Key);
            command.Parameters.AddWithValue("$displayName", descriptor.DisplayName);
            command.Parameters.AddWithValue("$unit", descriptor.Unit);
            command.Parameters.AddWithValue("$minimum", (object?)descriptor.Minimum ?? DBNull.Value);
            command.Parameters.AddWithValue("$maximum", (object?)descriptor.Maximum ?? DBNull.Value);
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveSamplesAsync(
        IEnumerable<MetricSample> samples,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = connection.BeginTransaction();

        foreach (var sample in samples)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO metric_samples(
                    id, descriptor_id, device_id, value, timestamp_utc,
                    source_kind, confidence, source, session_id)
                VALUES (
                    $id, $descriptorId, $deviceId, $value, $timestamp,
                    $sourceKind, $confidence, $source, $sessionId);
                """;
            command.Parameters.AddWithValue("$id", sample.Id.ToString("D"));
            command.Parameters.AddWithValue("$descriptorId", sample.DescriptorId.ToString("D"));
            command.Parameters.AddWithValue("$deviceId", sample.DeviceId.ToString("D"));
            command.Parameters.AddWithValue("$value", sample.Value);
            command.Parameters.AddWithValue("$timestamp", sample.Timestamp.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$sourceKind", (int)sample.SourceKind);
            command.Parameters.AddWithValue("$confidence", (int)sample.Confidence);
            command.Parameters.AddWithValue("$source", sample.Source);
            command.Parameters.AddWithValue("$sessionId", sample.SessionId?.ToString("D") ?? (object)DBNull.Value);
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<MetricSample>> ReadSamplesAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, descriptor_id, device_id, value, timestamp_utc,
                   source_kind, confidence, source, session_id
            FROM metric_samples
            ORDER BY timestamp_utc, id;
            """;

        var samples = new List<MetricSample>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            samples.Add(new MetricSample(
                Guid.Parse(reader.GetString(0)),
                Guid.Parse(reader.GetString(1)),
                Guid.Parse(reader.GetString(2)),
                reader.GetDouble(3),
                DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                (MetricSourceKind)reader.GetInt32(5),
                (MetricConfidence)reader.GetInt32(6),
                reader.GetString(7),
                reader.IsDBNull(8) ? null : Guid.Parse(reader.GetString(8))));
        }

        return samples;
    }

    public async Task<IReadOnlyList<TelemetryExportRow>> ReadExportRowsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT samples.timestamp_utc,
                   descriptors.metric_key,
                   descriptors.display_name,
                   descriptors.unit,
                   devices.stable_id,
                   devices.display_name,
                   devices.vendor,
                   samples.value,
                   samples.source_kind,
                   samples.confidence,
                   samples.source,
                   samples.session_id
            FROM metric_samples AS samples
            INNER JOIN metric_descriptors AS descriptors ON descriptors.id = samples.descriptor_id
            INNER JOIN devices ON devices.id = samples.device_id
            ORDER BY samples.timestamp_utc, samples.id;
            """;

        var rows = new List<TelemetryExportRow>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            rows.Add(new TelemetryExportRow(
                DateTimeOffset.Parse(reader.GetString(0), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6),
                reader.GetDouble(7),
                (MetricSourceKind)reader.GetInt32(8),
                (MetricConfidence)reader.GetInt32(9),
                reader.GetString(10),
                reader.IsDBNull(11) ? null : Guid.Parse(reader.GetString(11))));
        }

        return rows;
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        return connection;
    }
}

public sealed record TelemetryExportRow(
    DateTimeOffset Timestamp,
    string MetricKey,
    string MetricName,
    string Unit,
    string DeviceStableId,
    string DeviceName,
    string DeviceVendor,
    double Value,
    MetricSourceKind SourceKind,
    MetricConfidence Confidence,
    string Source,
    Guid? SessionId);
