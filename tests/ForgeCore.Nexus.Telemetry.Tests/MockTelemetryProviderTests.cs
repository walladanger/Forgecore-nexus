using ForgeCore.Nexus.Contracts;
using ForgeCore.Nexus.Telemetry;
using Xunit;

namespace ForgeCore.Nexus.Telemetry.Tests;

public sealed class MockTelemetryProviderTests
{
    [Fact]
    public async Task Provider_returns_six_percent_metrics_for_dual_gpu_with_timestamps()
    {
        var provider = new MockTelemetryProvider(seed: 42);
        var before = DateTimeOffset.UtcNow;

        var samples = await provider.SampleAsync(
            TelemetryRequest.Every(TimeSpan.FromSeconds(1)),
            CancellationToken.None);

        var after = DateTimeOffset.UtcNow;
        Assert.Equal(6, samples.Count);
        Assert.Equal(2, samples.Count(sample => sample.DescriptorId == MockTelemetryProvider.Descriptors[MockTelemetryProvider.GpuKey].Id));
        Assert.Equal(2, samples.Count(sample => sample.DescriptorId == MockTelemetryProvider.Descriptors[MockTelemetryProvider.VramKey].Id));
        Assert.All(MockTelemetryProvider.Descriptors.Values, descriptor => Assert.Equal("%", descriptor.Unit));
        Assert.All(samples, sample =>
        {
            Assert.InRange(sample.Value, 0, 100);
            Assert.InRange(sample.Timestamp, before, after);
            Assert.Equal(MetricSourceKind.Mock, sample.SourceKind);
        });
    }

    [Fact]
    public async Task Cancellation_stops_streaming()
    {
        var service = new TelemetrySamplingService(new MockTelemetryProvider(seed: 42));
        using var cancellation = new CancellationTokenSource();
        await using var enumerator = service
            .StreamAsync(TelemetryRequest.Every(TimeSpan.FromMinutes(1)), cancellation.Token)
            .GetAsyncEnumerator(cancellation.Token);

        Assert.True(await enumerator.MoveNextAsync());
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => { await enumerator.MoveNextAsync().AsTask(); });
    }
}
