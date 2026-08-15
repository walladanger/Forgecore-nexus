using System.Globalization;
using System.Text;

namespace ForgeCore.Nexus.Infrastructure;

public sealed class TelemetryCsvExporter(SqliteTelemetryRepository repository)
{
    public async Task<string> ExportAsync(
        string outputDirectory,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        Directory.CreateDirectory(outputDirectory);
        var rows = await repository.ReadExportRowsAsync(cancellationToken).ConfigureAwait(false);
        var path = Path.Combine(
            outputDirectory,
            $"ForgeCore-Nexus-0.5.1-Telemetry-{DateTimeOffset.Now:yyyyMMdd-HHmmss-fff}.csv");

        await using var stream = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.Read,
            bufferSize: 65_536,
            useAsync: true);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        await writer.WriteLineAsync(
            "timestamp_utc,metric_key,metric_name,value,unit,device_id,device_name,vendor,source_kind,confidence,source,session_id")
            .ConfigureAwait(false);

        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string[] columns =
            [
                row.Timestamp.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
                row.MetricKey,
                row.MetricName,
                row.Value.ToString("R", CultureInfo.InvariantCulture),
                row.Unit,
                row.DeviceStableId,
                row.DeviceName,
                row.DeviceVendor,
                row.SourceKind.ToString(),
                row.Confidence.ToString(),
                row.Source,
                row.SessionId?.ToString("D") ?? string.Empty
            ];
            await writer.WriteLineAsync(string.Join(',', columns.Select(Escape))).ConfigureAwait(false);
        }

        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
        return path;
    }

    private static string Escape(string value)
    {
        if (!value.Contains(',') && !value.Contains('"') && !value.Contains('\r') && !value.Contains('\n'))
        {
            return value;
        }

        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
