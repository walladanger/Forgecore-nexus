using ForgeCore.Nexus.Contracts;
using ForgeCore.Nexus.Infrastructure;
using ForgeCore.Nexus.Telemetry;
using Microsoft.Data.Sqlite;
using Xunit;

namespace ForgeCore.Nexus.Infrastructure.Tests;

public sealed class TelemetryCsvExporterTests
{
    [Fact]
    public async Task Export_contains_metric_device_units_and_provenance()
    {
        var directory = Path.Combine(Path.GetTempPath(), "forgecore-nexus-csv-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var repository = new SqliteTelemetryRepository(Path.Combine(directory, "telemetry.db"));
            await repository.InitializeAsync();
            var descriptor = MockTelemetryProvider.Descriptors[MockTelemetryProvider.CpuKey];
            await repository.UpsertCatalogAsync([MockTelemetryProvider.CpuDevice], [descriptor]);
            await repository.SaveSamplesAsync(
            [
                new MetricSample(
                    Guid.NewGuid(),
                    descriptor.Id,
                    MockTelemetryProvider.CpuDevice.Id,
                    42.5,
                    DateTimeOffset.UtcNow,
                    MetricSourceKind.Mock,
                    MetricConfidence.High,
                    "CSV test")
            ]);

            var exporter = new TelemetryCsvExporter(repository);
            var path = await exporter.ExportAsync(Path.Combine(directory, "exports"));
            var csv = await File.ReadAllTextAsync(path);

            Assert.Contains("cpu.utilization", csv, StringComparison.Ordinal);
            Assert.Contains("mock:cpu:0", csv, StringComparison.Ordinal);
            Assert.Contains(",%,", csv, StringComparison.Ordinal);
            Assert.Contains("CSV test", csv, StringComparison.Ordinal);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
