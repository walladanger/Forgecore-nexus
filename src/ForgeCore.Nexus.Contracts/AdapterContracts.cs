namespace ForgeCore.Nexus.Contracts;

public sealed record AdapterHealth(bool IsAvailable, string Status, DateTimeOffset CheckedAt);

public interface IRuntimeAdapter
{
    string Id { get; }
    Task<AdapterHealth> CheckHealthAsync(CancellationToken cancellationToken);
}

public interface IAgentAdapter
{
    string Id { get; }
    Task<AdapterHealth> CheckHealthAsync(CancellationToken cancellationToken);
}

public interface IPowerMeterAdapter
{
    string Id { get; }
    Task<MetricSample?> ReadPowerAsync(CancellationToken cancellationToken);
}
