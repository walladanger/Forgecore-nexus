namespace ForgeCore.Nexus.Contracts;

public enum ConfigurationChangeState
{
    Requested,
    Saved,
    Effective,
    Verified,
    Unsupported,
    Unknown,
    Failed,
    RolledBack
}

public sealed record ConfigurationChange(
    string Key,
    string? PreviousValue,
    string RequestedValue);

public sealed record ConfigurationChangeSet(
    Guid Id,
    string AdapterId,
    IReadOnlyList<ConfigurationChange> Changes,
    DateTimeOffset RequestedAt);

public sealed record ConfigurationTransactionResult(
    Guid ChangeSetId,
    ConfigurationChangeState State,
    string Message,
    DateTimeOffset CompletedAt);

/// <summary>Applies, reads back, verifies, and rolls back a configuration change as one auditable transaction.</summary>
public interface IConfigurationTransactionHandler
{
    Task<ConfigurationTransactionResult> ExecuteAsync(
        ConfigurationChangeSet changeSet,
        CancellationToken cancellationToken);
}
