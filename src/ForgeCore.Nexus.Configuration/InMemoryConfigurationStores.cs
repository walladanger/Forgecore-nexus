using ForgeCore.Nexus.Contracts;

namespace ForgeCore.Nexus.Configuration;

public sealed class InMemoryConfigurationAuditStore : IConfigurationAuditStore
{
    private readonly List<ConfigurationAuditEvent> _events = [];
    private readonly object _gate = new();

    public Task AppendAsync(
        ConfigurationAuditEvent auditEvent,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _events.Add(auditEvent);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ConfigurationAuditEvent>> ReadAsync(
        Guid changeSetId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<ConfigurationAuditEvent>>(
                _events.Where(auditEvent => auditEvent.ChangeSetId == changeSetId)
                    .OrderBy(auditEvent => auditEvent.OccurredAt)
                    .ToArray());
        }
    }
}

public sealed class InMemoryConfigurationProfileStore : IConfigurationProfileStore
{
    private readonly Dictionary<Guid, ConfigurationProfile> _profiles = [];
    private readonly object _gate = new();

    public Task SaveAsync(
        ConfigurationProfile profile,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(profile.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(profile.AdapterId);
        if (profile.Settings.Any(pair =>
                ConfigurationSafetyPolicy.LooksSensitive(pair.Key) ||
                ConfigurationSafetyPolicy.LooksLikeSecretValue(pair.Value)))
        {
            throw new InvalidOperationException("Configuration profiles cannot contain credential or secret settings.");
        }

        lock (_gate)
        {
            _profiles[profile.Id] = profile;
        }

        return Task.CompletedTask;
    }

    public Task<ConfigurationProfile?> GetAsync(
        Guid profileId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _profiles.TryGetValue(profileId, out var profile);
            return Task.FromResult(profile);
        }
    }

    public Task<IReadOnlyList<ConfigurationProfile>> ListAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<ConfigurationProfile>>(
                _profiles.Values.OrderBy(profile => profile.Name, StringComparer.OrdinalIgnoreCase).ToArray());
        }
    }

    public Task<bool> DeleteAsync(
        Guid profileId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(_profiles.Remove(profileId));
        }
    }
}
