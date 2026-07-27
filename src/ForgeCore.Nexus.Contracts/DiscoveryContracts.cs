namespace ForgeCore.Nexus.Contracts;

public sealed record RuntimeDiscovery(
    string Id,
    string DisplayName,
    bool IsInstalled,
    bool IsRunning,
    bool IsApiAvailable,
    string? Version,
    Uri? Endpoint,
    IReadOnlyList<string> ActiveModels,
    string Status,
    DateTimeOffset CheckedAt);

public sealed record AgentDiscovery(
    string Id,
    string DisplayName,
    bool IsInstalled,
    string? ExecutablePath,
    string? Version,
    string? ConfigurationPath,
    string Status,
    DateTimeOffset CheckedAt);

public interface IRuntimeDiscoveryProvider
{
    Task<RuntimeDiscovery> DiscoverAsync(CancellationToken cancellationToken);
}

public interface IAgentDiscoveryProvider
{
    Task<AgentDiscovery> DiscoverAsync(CancellationToken cancellationToken);
}
