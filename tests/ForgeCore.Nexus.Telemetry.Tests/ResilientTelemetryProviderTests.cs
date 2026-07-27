using ForgeCore.Nexus.Contracts;
using ForgeCore.Nexus.Telemetry;
using Xunit;

namespace ForgeCore.Nexus.Telemetry.Tests;

public sealed class ResilientTelemetryProviderTests
{
    [Fact]
    public async Task Healthy_provider_continues_when_another_provider_fails()
    {
        var mock = new MockTelemetryProvider(seed: 42);
        var failure = new FailingProvider();
        var provider = new ResilientTelemetryProvider(
            [failure, mock],
            [mock],
            [mock]);

        var samples = await provider.SampleAsync(
            TelemetryRequest.Every(TimeSpan.FromSeconds(1)),
            CancellationToken.None);

        Assert.Equal(4, samples.Count);
        Assert.Contains(
            provider.ProviderStatuses,
            status => status.ProviderName == failure.Name && !status.IsAvailable);
        Assert.Contains(
            provider.ProviderStatuses,
            status => status.ProviderName == mock.Name && status.IsAvailable);
    }

    private sealed class FailingProvider : ITelemetryProvider
    {
        public string Name => "Expected test failure";

        public Task<IReadOnlyList<MetricSample>> SampleAsync(
            TelemetryRequest request,
            CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Provider unavailable");
    }
}
