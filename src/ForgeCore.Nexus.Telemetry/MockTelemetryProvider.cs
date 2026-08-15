using ForgeCore.Nexus.Contracts;
using ForgeCore.Nexus.Core;

namespace ForgeCore.Nexus.Telemetry;

public sealed class MockTelemetryProvider : ITelemetryProvider, IHardwareInventoryProvider, ITelemetryCatalogProvider
{
    public const string CpuKey = "cpu.utilization";
    public const string RamKey = "ram.utilization";
    public const string GpuKey = "gpu.utilization";
    public const string VramKey = "gpu.vram.utilization";

    public static readonly DeviceIdentity CpuDevice =
        new(Guid.Parse("3f265ee7-38f2-4c8f-9aa2-fb8ce21e4711"), "mock:cpu:0", "Mock CPU", "ForgeCore");
    public static readonly DeviceIdentity RamDevice =
        new(Guid.Parse("809f9b16-b6f3-4185-827d-3caad130a7d2"), "mock:ram:0", "Mock System RAM", "ForgeCore");
    public static readonly DeviceIdentity GpuDevice =
        new(Guid.Parse("cc7ea3da-f418-41eb-b828-e4fca9d8d336"), "mock:gpu:0", "Mock RTX 3090 #1", "ForgeCore");
    public static readonly DeviceIdentity SecondGpuDevice =
        new(Guid.Parse("ebd1b7f3-5a40-4375-83bb-6d86c8b2d7f1"), "mock:gpu:1", "Mock RTX 3090 #2", "ForgeCore");

    public static readonly IReadOnlyDictionary<string, MetricDescriptor> Descriptors =
        new Dictionary<string, MetricDescriptor>(StringComparer.Ordinal)
        {
            [CpuKey] = new(MetricIdentity.ForKey(CpuKey), CpuKey, "CPU", "%", 0, 100),
            [RamKey] = new(MetricIdentity.ForKey(RamKey), RamKey, "RAM", "%", 0, 100),
            [GpuKey] = new(MetricIdentity.ForKey(GpuKey), GpuKey, "GPU", "%", 0, 100),
            [VramKey] = new(MetricIdentity.ForKey(VramKey), VramKey, "VRAM", "%", 0, 100)
        };

    private readonly Random _random;

    public MockTelemetryProvider(int? seed = null) => _random = seed.HasValue ? new Random(seed.Value) : Random.Shared;

    public string Name => "ForgeCore mock telemetry";

    public Task<IReadOnlyList<HardwareDevice>> DiscoverAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<HardwareDevice> devices =
        [
            new(CpuDevice, HardwareDeviceKind.Cpu),
            new(RamDevice, HardwareDeviceKind.Memory),
            new(GpuDevice, HardwareDeviceKind.Gpu),
            new(SecondGpuDevice, HardwareDeviceKind.Gpu)
        ];
        return Task.FromResult(devices);
    }

    public Task<IReadOnlyList<MetricDescriptor>> DiscoverMetricsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<MetricDescriptor>>([.. Descriptors.Values]);
    }

    public Task<IReadOnlyList<MetricSample>> SampleAsync(
        TelemetryRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var timestamp = DateTimeOffset.UtcNow;
        var requested = request.MetricKeys is null
            ? null
            : new HashSet<string>(request.MetricKeys, StringComparer.Ordinal);

        var samples = new List<MetricSample>(6);
        Add(CpuKey, CpuDevice.Id, 22, 78);
        Add(RamKey, RamDevice.Id, 38, 72);
        Add(GpuKey, GpuDevice.Id, 8, 96);
        Add(VramKey, GpuDevice.Id, 24, 88);
        Add(GpuKey, SecondGpuDevice.Id, 6, 94);
        Add(VramKey, SecondGpuDevice.Id, 20, 86);
        return Task.FromResult<IReadOnlyList<MetricSample>>(samples);

        void Add(string key, Guid deviceId, int minimum, int maximum)
        {
            if (requested is not null && !requested.Contains(key))
            {
                return;
            }

            samples.Add(new MetricSample(
                Guid.NewGuid(),
                Descriptors[key].Id,
                deviceId,
                _random.Next(minimum, maximum + 1),
                timestamp,
                MetricSourceKind.Mock,
                MetricConfidence.High,
                Name));
        }
    }
}
