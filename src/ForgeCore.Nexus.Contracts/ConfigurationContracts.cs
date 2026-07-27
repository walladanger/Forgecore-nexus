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

public enum ConfigurationTransactionStage
{
    Requested,
    SafetyValidation,
    Preflight,
    Backup,
    Apply,
    Restart,
    Readback,
    HealthCheck,
    SmokeTest,
    Verified,
    Rollback,
    Completed
}

public enum ConfigurationRestartRequirement
{
    None,
    Adapter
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
    DateTimeOffset CompletedAt,
    IReadOnlyList<ConfigurationAuditEvent>? Events = null);

public sealed record ConfigurationSettingCapability(
    string Key,
    string Category,
    bool RequiresRestart = false,
    bool IsSensitive = false);

public sealed record ConfigurationPreflightResult(
    bool Succeeded,
    string Message)
{
    public static ConfigurationPreflightResult Success(string message = "Preflight passed.") =>
        new(true, message);

    public static ConfigurationPreflightResult Failure(string message) =>
        new(false, message);
}

public sealed record ConfigurationValidationResult(
    bool Succeeded,
    string Message)
{
    public static ConfigurationValidationResult Success(string message) =>
        new(true, message);

    public static ConfigurationValidationResult Failure(string message) =>
        new(false, message);
}

public sealed record ConfigurationBackup(
    Guid Id,
    bool PreviousStateExisted,
    string? Location,
    DateTimeOffset CapturedAt);

public sealed record ConfigurationAuditEvent(
    Guid Id,
    Guid ChangeSetId,
    string AdapterId,
    ConfigurationTransactionStage Stage,
    ConfigurationChangeState State,
    string Message,
    DateTimeOffset OccurredAt);

public sealed record ConfigurationProfile(
    Guid Id,
    string Name,
    string AdapterId,
    IReadOnlyDictionary<string, string> Settings,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>Applies, reads back, verifies, and rolls back a configuration change as one auditable transaction.</summary>
public interface IConfigurationTransactionHandler
{
    Task<ConfigurationTransactionResult> ExecuteAsync(
        ConfigurationChangeSet changeSet,
        CancellationToken cancellationToken);
}

/// <summary>
/// Adapter boundary for software configuration. Early adapters must never expose
/// firmware, voltage, clocks, fan curves, driver, BIOS, or OS security writes.
/// </summary>
public interface IConfigurationAdapter
{
    string Id { get; }
    IReadOnlyCollection<ConfigurationSettingCapability> Capabilities { get; }

    Task<ConfigurationPreflightResult> PreflightAsync(
        ConfigurationChangeSet changeSet,
        CancellationToken cancellationToken);

    Task<ConfigurationBackup> BackupAsync(
        ConfigurationChangeSet changeSet,
        CancellationToken cancellationToken);

    Task ApplyAsync(
        ConfigurationChangeSet changeSet,
        CancellationToken cancellationToken);

    ConfigurationRestartRequirement GetRestartRequirement(ConfigurationChangeSet changeSet);

    Task RestartAsync(CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<string, string?>> ReadbackAsync(
        ConfigurationChangeSet changeSet,
        CancellationToken cancellationToken);

    Task<ConfigurationValidationResult> CheckHealthAsync(CancellationToken cancellationToken);

    Task<ConfigurationValidationResult> SmokeTestAsync(
        ConfigurationChangeSet changeSet,
        CancellationToken cancellationToken);

    Task RollbackAsync(ConfigurationBackup backup, CancellationToken cancellationToken);
}

public interface IConfigurationAuditStore
{
    Task AppendAsync(
        ConfigurationAuditEvent auditEvent,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ConfigurationAuditEvent>> ReadAsync(
        Guid changeSetId,
        CancellationToken cancellationToken = default);
}

public interface IConfigurationProfileStore
{
    Task SaveAsync(
        ConfigurationProfile profile,
        CancellationToken cancellationToken = default);

    Task<ConfigurationProfile?> GetAsync(
        Guid profileId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ConfigurationProfile>> ListAsync(
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid profileId,
        CancellationToken cancellationToken = default);
}
