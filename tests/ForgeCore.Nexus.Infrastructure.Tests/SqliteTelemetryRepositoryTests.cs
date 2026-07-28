using ForgeCore.Nexus.Contracts;
using ForgeCore.Nexus.Infrastructure;
using ForgeCore.Nexus.Telemetry;
using Microsoft.Data.Sqlite;
using Xunit;

namespace ForgeCore.Nexus.Infrastructure.Tests;

public sealed class SqliteTelemetryRepositoryTests
{
    [Fact]
    public async Task Sample_round_trips_through_SQLite()
    {
        var directory = Path.Combine(Path.GetTempPath(), "forgecore-nexus-tests", Guid.NewGuid().ToString("N"));
        var databasePath = Path.Combine(directory, "telemetry.db");

        try
        {
            var repository = new SqliteTelemetryRepository(databasePath);
            await repository.InitializeAsync();
            await repository.UpsertCatalogAsync(
                [MockTelemetryProvider.CpuDevice],
                [MockTelemetryProvider.Descriptors[MockTelemetryProvider.CpuKey]]);

            var expected = new MetricSample(
                Guid.NewGuid(),
                MockTelemetryProvider.Descriptors[MockTelemetryProvider.CpuKey].Id,
                MockTelemetryProvider.CpuDevice.Id,
                48.5,
                DateTimeOffset.UtcNow,
                MetricSourceKind.Mock,
                MetricConfidence.High,
                "test");

            await repository.SaveSamplesAsync([expected]);
            var actual = Assert.Single(await repository.ReadSamplesAsync());

            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.DescriptorId, actual.DescriptorId);
            Assert.Equal(expected.DeviceId, actual.DeviceId);
            Assert.Equal(expected.Value, actual.Value);
            Assert.Equal(expected.SourceKind, actual.SourceKind);
            Assert.Equal(expected.Confidence, actual.Confidence);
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
