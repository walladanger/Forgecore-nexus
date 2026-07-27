using ForgeCore.Nexus.Contracts;

namespace ForgeCore.Nexus.Configuration;

public sealed class SafeConfigurationTransactionHandler : IConfigurationTransactionHandler
{
    private readonly IReadOnlyDictionary<string, IConfigurationAdapter> _adapters;
    private readonly IConfigurationAuditStore _auditStore;
    private readonly TimeProvider _timeProvider;

    public SafeConfigurationTransactionHandler(
        IEnumerable<IConfigurationAdapter> adapters,
        IConfigurationAuditStore auditStore,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(adapters);
        _auditStore = auditStore ?? throw new ArgumentNullException(nameof(auditStore));
        _timeProvider = timeProvider ?? TimeProvider.System;
        _adapters = adapters.ToDictionary(adapter => adapter.Id, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<ConfigurationTransactionResult> ExecuteAsync(
        ConfigurationChangeSet changeSet,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(changeSet);
        var events = new List<ConfigurationAuditEvent>();

        if (!_adapters.TryGetValue(changeSet.AdapterId, out var adapter))
        {
            return await CompleteWithoutAdapterAsync(
                changeSet,
                ConfigurationChangeState.Unsupported,
                $"Configuration adapter '{changeSet.AdapterId}' is not registered.",
                events,
                cancellationToken).ConfigureAwait(false);
        }

        await AuditAsync(
            changeSet,
            ConfigurationTransactionStage.Requested,
            ConfigurationChangeState.Requested,
            "Configuration transaction requested.",
            events,
            cancellationToken).ConfigureAwait(false);

        var safety = ConfigurationSafetyPolicy.Validate(changeSet, adapter);
        await AuditAsync(
            changeSet,
            ConfigurationTransactionStage.SafetyValidation,
            safety.IsAllowed ? ConfigurationChangeState.Requested : safety.RejectedState,
            safety.Message,
            events,
            cancellationToken).ConfigureAwait(false);
        if (!safety.IsAllowed)
        {
            return Result(changeSet.Id, safety.RejectedState, safety.Message, events);
        }

        ConfigurationBackup? backup = null;
        var applyStarted = false;

        try
        {
            var preflight = await adapter.PreflightAsync(changeSet, cancellationToken).ConfigureAwait(false);
            await AuditAsync(
                changeSet,
                ConfigurationTransactionStage.Preflight,
                preflight.Succeeded ? ConfigurationChangeState.Requested : ConfigurationChangeState.Failed,
                preflight.Message,
                events,
                cancellationToken).ConfigureAwait(false);
            if (!preflight.Succeeded)
            {
                return Result(changeSet.Id, ConfigurationChangeState.Failed, preflight.Message, events);
            }

            backup = await adapter.BackupAsync(changeSet, cancellationToken).ConfigureAwait(false);
            await AuditAsync(
                changeSet,
                ConfigurationTransactionStage.Backup,
                ConfigurationChangeState.Requested,
                backup.PreviousStateExisted
                    ? "Existing adapter state was backed up."
                    : "Backup checkpoint recorded; no previous state existed.",
                events,
                cancellationToken).ConfigureAwait(false);

            applyStarted = true;
            await adapter.ApplyAsync(changeSet, cancellationToken).ConfigureAwait(false);
            await AuditAsync(
                changeSet,
                ConfigurationTransactionStage.Apply,
                ConfigurationChangeState.Saved,
                "Requested settings were written by the adapter.",
                events,
                cancellationToken).ConfigureAwait(false);

            if (adapter.GetRestartRequirement(changeSet) == ConfigurationRestartRequirement.Adapter)
            {
                await adapter.RestartAsync(cancellationToken).ConfigureAwait(false);
                await AuditAsync(
                    changeSet,
                    ConfigurationTransactionStage.Restart,
                    ConfigurationChangeState.Saved,
                    "The adapter completed its minimum required restart.",
                    events,
                    cancellationToken).ConfigureAwait(false);
            }

            var readback = await adapter.ReadbackAsync(changeSet, cancellationToken).ConfigureAwait(false);
            var mismatch = FindReadbackMismatch(changeSet, readback);
            if (mismatch is not null)
            {
                throw new ConfigurationVerificationException(mismatch);
            }

            await AuditAsync(
                changeSet,
                ConfigurationTransactionStage.Readback,
                ConfigurationChangeState.Effective,
                "Effective values matched every requested value.",
                events,
                cancellationToken).ConfigureAwait(false);

            var health = await adapter.CheckHealthAsync(cancellationToken).ConfigureAwait(false);
            if (!health.Succeeded)
            {
                throw new ConfigurationVerificationException($"Health check failed: {health.Message}");
            }

            await AuditAsync(
                changeSet,
                ConfigurationTransactionStage.HealthCheck,
                ConfigurationChangeState.Effective,
                health.Message,
                events,
                cancellationToken).ConfigureAwait(false);

            var smoke = await adapter.SmokeTestAsync(changeSet, cancellationToken).ConfigureAwait(false);
            if (!smoke.Succeeded)
            {
                throw new ConfigurationVerificationException($"Smoke test failed: {smoke.Message}");
            }

            await AuditAsync(
                changeSet,
                ConfigurationTransactionStage.SmokeTest,
                ConfigurationChangeState.Effective,
                smoke.Message,
                events,
                cancellationToken).ConfigureAwait(false);
            await AuditAsync(
                changeSet,
                ConfigurationTransactionStage.Verified,
                ConfigurationChangeState.Verified,
                "Configuration transaction verified successfully.",
                events,
                cancellationToken).ConfigureAwait(false);

            return Result(
                changeSet.Id,
                ConfigurationChangeState.Verified,
                "Requested settings are saved, effective, healthy, and verified.",
                events);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException and not StackOverflowException)
        {
            var failure = Sanitize(exception.Message);
            if (applyStarted && backup is not null)
            {
                return await RollbackAsync(
                    changeSet,
                    adapter,
                    backup,
                    failure,
                    events).ConfigureAwait(false);
            }

            await AuditAsync(
                changeSet,
                ConfigurationTransactionStage.Completed,
                ConfigurationChangeState.Failed,
                failure,
                events,
                CancellationToken.None).ConfigureAwait(false);
            return Result(changeSet.Id, ConfigurationChangeState.Failed, failure, events);
        }
    }

    private async Task<ConfigurationTransactionResult> RollbackAsync(
        ConfigurationChangeSet changeSet,
        IConfigurationAdapter adapter,
        ConfigurationBackup backup,
        string failure,
        List<ConfigurationAuditEvent> events)
    {
        try
        {
            await adapter.RollbackAsync(backup, CancellationToken.None).ConfigureAwait(false);
            await AuditAsync(
                changeSet,
                ConfigurationTransactionStage.Rollback,
                ConfigurationChangeState.RolledBack,
                $"Verification failed and the previous state was restored: {failure}",
                events,
                CancellationToken.None).ConfigureAwait(false);
            return Result(
                changeSet.Id,
                ConfigurationChangeState.RolledBack,
                $"The change failed verification and was rolled back: {failure}",
                events);
        }
        catch (Exception rollbackException) when (
            rollbackException is not OutOfMemoryException and not StackOverflowException)
        {
            var message =
                $"Configuration failed ({failure}) and rollback also failed ({Sanitize(rollbackException.Message)}).";
            await AuditAsync(
                changeSet,
                ConfigurationTransactionStage.Rollback,
                ConfigurationChangeState.Failed,
                message,
                events,
                CancellationToken.None).ConfigureAwait(false);
            return Result(changeSet.Id, ConfigurationChangeState.Failed, message, events);
        }
    }

    private async Task<ConfigurationTransactionResult> CompleteWithoutAdapterAsync(
        ConfigurationChangeSet changeSet,
        ConfigurationChangeState state,
        string message,
        List<ConfigurationAuditEvent> events,
        CancellationToken cancellationToken)
    {
        await AuditAsync(
            changeSet,
            ConfigurationTransactionStage.SafetyValidation,
            state,
            message,
            events,
            cancellationToken).ConfigureAwait(false);
        return Result(changeSet.Id, state, message, events);
    }

    private async Task AuditAsync(
        ConfigurationChangeSet changeSet,
        ConfigurationTransactionStage stage,
        ConfigurationChangeState state,
        string message,
        List<ConfigurationAuditEvent> events,
        CancellationToken cancellationToken)
    {
        var auditEvent = new ConfigurationAuditEvent(
            Guid.NewGuid(),
            changeSet.Id,
            changeSet.AdapterId,
            stage,
            state,
            Sanitize(message),
            _timeProvider.GetUtcNow());
        await _auditStore.AppendAsync(auditEvent, cancellationToken).ConfigureAwait(false);
        events.Add(auditEvent);
    }

    private ConfigurationTransactionResult Result(
        Guid changeSetId,
        ConfigurationChangeState state,
        string message,
        IReadOnlyList<ConfigurationAuditEvent> events) =>
        new(changeSetId, state, Sanitize(message), _timeProvider.GetUtcNow(), events);

    private static string? FindReadbackMismatch(
        ConfigurationChangeSet changeSet,
        IReadOnlyDictionary<string, string?> readback)
    {
        foreach (var change in changeSet.Changes)
        {
            if (!readback.TryGetValue(change.Key, out var effective))
            {
                return $"Readback did not return setting '{change.Key}'.";
            }

            if (!string.Equals(change.RequestedValue, effective, StringComparison.Ordinal))
            {
                return $"Readback for setting '{change.Key}' did not match the requested value.";
            }
        }

        return null;
    }

    private static string Sanitize(string message)
    {
        var sanitized = string.IsNullOrWhiteSpace(message)
            ? "No diagnostic message was supplied."
            : message.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return sanitized.Length <= 500 ? sanitized : sanitized[..500];
    }
}

internal sealed class ConfigurationVerificationException(string message) : Exception(message);
