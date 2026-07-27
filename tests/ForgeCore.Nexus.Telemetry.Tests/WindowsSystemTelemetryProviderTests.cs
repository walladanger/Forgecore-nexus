using ForgeCore.Nexus.Contracts;
using ForgeCore.Nexus.Platform.Windows;
using Xunit;

namespace ForgeCore.Nexus.Telemetry.Tests;

public sealed class WindowsSystemTelemetryProviderTests
{
    [Fact]
    public async Task Windows_provider_discovers_cpu_memory_and_timestamped_samples()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var provider = new WindowsSystemTelemetryProvider();
        var devices = await provider.DiscoverAsync(CancellationToken.None);
        var samples = await provider.SampleAsync(
            TelemetryRequest.Every(TimeSpan.FromSeconds(1)),
            CancellationToken.None);

        Assert.Contains(devices, device => device.Kind == HardwareDeviceKind.Cpu);
        Assert.Contains(devices, device => device.Kind == HardwareDeviceKind.Memory);
        Assert.NotEmpty(samples);
        Assert.All(samples, sample => Assert.NotEqual(default, sample.Timestamp));
    }
}
