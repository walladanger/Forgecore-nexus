namespace ForgeCore.Nexus.Contracts;

public enum HardwareDeviceKind
{
    Cpu,
    Memory,
    Gpu,
    Storage,
    PowerMeter,
    Unknown
}

public enum MetricSourceKind
{
    Actual,
    Reported,
    Inferred,
    Estimated,
    Mock
}

public enum MetricConfidence
{
    Unknown,
    Low,
    Medium,
    High
}

public sealed record DeviceIdentity(
    Guid Id,
    string StableId,
    string DisplayName,
    string Vendor);

public sealed record HardwareDevice(
    DeviceIdentity Identity,
    HardwareDeviceKind Kind,
    IReadOnlyDictionary<string, string>? Properties = null);

public sealed record MetricDescriptor(
    Guid Id,
    string Key,
    string DisplayName,
    string Unit,
    double? Minimum = null,
    double? Maximum = null);

/// <summary>A single timestamped observation with provenance and device identity.</summary>
public sealed record MetricSample(
    Guid Id,
    Guid DescriptorId,
    Guid DeviceId,
    double Value,
    DateTimeOffset Timestamp,
    MetricSourceKind SourceKind,
    MetricConfidence Confidence,
    string Source,
    Guid? SessionId = null);

public sealed record TelemetryRequest(
    TimeSpan Interval,
    IReadOnlyCollection<string>? MetricKeys = null)
{
    public static TelemetryRequest Every(TimeSpan interval) => new(interval);
}

public interface ITelemetryProvider
{
    string Name { get; }

    Task<IReadOnlyList<MetricSample>> SampleAsync(
        TelemetryRequest request,
        CancellationToken cancellationToken);
}

public interface IHardwareInventoryProvider
{
    Task<IReadOnlyList<HardwareDevice>> DiscoverAsync(CancellationToken cancellationToken);
}

/// <summary>Publishes the metric catalog a telemetry provider can emit.</summary>
public interface ITelemetryCatalogProvider
{
    Task<IReadOnlyList<MetricDescriptor>> DiscoverMetricsAsync(CancellationToken cancellationToken);
}

public sealed record TelemetryProviderStatus(
    string ProviderName,
    bool IsAvailable,
    string Message,
    DateTimeOffset CheckedAt);
