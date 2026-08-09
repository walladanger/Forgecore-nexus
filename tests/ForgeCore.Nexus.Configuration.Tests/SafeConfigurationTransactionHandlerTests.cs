using ForgeCore.Nexus.Configuration;
using ForgeCore.Nexus.Contracts;
using Xunit;

namespace ForgeCore.Nexus.Configuration.Tests;

public sealed class SafeConfigurationTransactionHandlerTests
{
    [Fact]
    public async Task Verified_transaction_runs_the_required_pipeline_in_order()
    {
        var adapter = new RecordingAdapter();
        var audit = new InMemoryConfigurationAuditStore();
        var handler = new SafeConfigurationTransactionHandler([adapter], audit);
        var changeSet = ChangeSet("private-model-name");

        var result = await handler.ExecuteAsync(changeSet, CancellationToken.None);

        Assert.Equal(ConfigurationChangeState.Verified, result.State);
        string[] expectedCalls = ["preflight", "backup", "apply", "readback", "health", "smoke"];
        Assert.Equal(expectedCalls, adapter.Calls);
        Assert.Contains(result.Events!, item =>
            item.Stage == ConfigurationTransactionStage.Readback &&
            item.State == ConfigurationChangeState.Effective);
        Assert.Contains(result.Events!, item =>
            item.Stage == ConfigurationTransactionStage.Verified &&
            item.State == ConfigurationChangeState.Verified);
        Assert.DoesNotContain(result.Events!, item =>
            item.Message.Contains("private-model-name", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Readback_mismatch_triggers_rollback()
    {
        var adapter = new RecordingAdapter { ReadbackMatches = false };
        var audit = new InMemoryConfigurationAuditStore();
        var handler = new SafeConfigurationTransactionHandler([adapter], audit);

        var result = await handler.ExecuteAsync(ChangeSet("model-a"), CancellationToken.None);

        Assert.Equal(ConfigurationChangeState.RolledBack, result.State);
        Assert.True(adapter.RollbackCalled);
        Assert.Contains(result.Events!, item =>
            item.Stage == ConfigurationTransactionStage.Rollback &&
            item.State == ConfigurationChangeState.RolledBack);
    }

    [Fact]
    public async Task Unsupported_setting_is_rejected_before_preflight_or_apply()
    {
        var adapter = new RecordingAdapter();
        var handler = new SafeConfigurationTransactionHandler(
            [adapter],
            new InMemoryConfigurationAuditStore());
        var changeSet = new ConfigurationChangeSet(
            Guid.NewGuid(),
            RecordingAdapter.AdapterId,
            [new ConfigurationChange("runtime.unsupported", null, "value")],
            DateTimeOffset.UtcNow);

        var result = await handler.ExecuteAsync(changeSet, CancellationToken.None);

        Assert.Equal(ConfigurationChangeState.Unsupported, result.State);
        Assert.Empty(adapter.Calls);
    }

    [Fact]
    public async Task Secret_like_setting_is_rejected_and_never_written()
    {
        var adapter = new RecordingAdapter(includeSensitiveCapability: true);
        var handler = new SafeConfigurationTransactionHandler(
            [adapter],
            new InMemoryConfigurationAuditStore());
        var changeSet = new ConfigurationChangeSet(
            Guid.NewGuid(),
            RecordingAdapter.AdapterId,
            [new ConfigurationChange("runtime.api-token", null, "github_pat_not-a-real-secret")],
            DateTimeOffset.UtcNow);

        var result = await handler.ExecuteAsync(changeSet, CancellationToken.None);

        Assert.Equal(ConfigurationChangeState.Unsupported, result.State);
        Assert.Empty(adapter.Calls);
        Assert.DoesNotContain(result.Events!, item =>
            item.Message.Contains("github_pat_not-a-real-secret", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sandbox_adapter_proves_backup_apply_readback_and_verification()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "forgecore-nexus-configuration-tests",
            Guid.NewGuid().ToString("N"));
        try
        {
            var adapter = new SandboxConfigurationAdapter(directory);
            var handler = new SafeConfigurationTransactionHandler(
                [adapter],
                new InMemoryConfigurationAuditStore());
            var changeSet = new ConfigurationChangeSet(
                Guid.NewGuid(),
                SandboxConfigurationAdapter.AdapterId,
                [
                    new ConfigurationChange(
                        SandboxConfigurationAdapter.ContextTargetKey,
                        null,
                        "32768"),
                    new ConfigurationChange(
                        SandboxConfigurationAdapter.LocalEndpointKey,
                        null,
                        "http://127.0.0.1:11434")
                ],
                DateTimeOffset.UtcNow);

            var result = await handler.ExecuteAsync(changeSet, CancellationToken.None);

            Assert.Equal(ConfigurationChangeState.Verified, result.State);
            Assert.True(File.Exists(adapter.StateFilePath));
            var readback = await adapter.ReadbackAsync(changeSet, CancellationToken.None);
            Assert.Equal("32768", readback[SandboxConfigurationAdapter.ContextTargetKey]);
            Assert.Equal("http://127.0.0.1:11434", readback[SandboxConfigurationAdapter.LocalEndpointKey]);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static ConfigurationChangeSet ChangeSet(string requestedValue) =>
        new(
            Guid.NewGuid(),
            RecordingAdapter.AdapterId,
            [new ConfigurationChange(RecordingAdapter.SettingKey, null, requestedValue)],
            DateTimeOffset.UtcNow);

    private sealed class RecordingAdapter : IConfigurationAdapter
    {
        public const string AdapterId = "recording";
        public const string SettingKey = "runtime.selected-model";

        public RecordingAdapter(bool includeSensitiveCapability = false)
        {
            var capabilities = new List<ConfigurationSettingCapability>
            {
                new(SettingKey, "runtime-config")
            };
            if (includeSensitiveCapability)
            {
                capabilities.Add(new("runtime.api-token", "runtime-config", IsSensitive: true));
            }

            Capabilities = capabilities;
        }

        public string Id => AdapterId;
        public IReadOnlyCollection<ConfigurationSettingCapability> Capabilities { get; }
        public List<string> Calls { get; } = [];
        public bool ReadbackMatches { get; init; } = true;
        public bool RollbackCalled { get; private set; }

        public Task<ConfigurationPreflightResult> PreflightAsync(
            ConfigurationChangeSet changeSet,
            CancellationToken cancellationToken)
        {
            Calls.Add("preflight");
            return Task.FromResult(ConfigurationPreflightResult.Success());
        }

        public Task<ConfigurationBackup> BackupAsync(
            ConfigurationChangeSet changeSet,
            CancellationToken cancellationToken)
        {
            Calls.Add("backup");
            return Task.FromResult(new ConfigurationBackup(
                Guid.NewGuid(),
                true,
                null,
                DateTimeOffset.UtcNow));
        }

        public Task ApplyAsync(
            ConfigurationChangeSet changeSet,
            CancellationToken cancellationToken)
        {
            Calls.Add("apply");
            return Task.CompletedTask;
        }

        public ConfigurationRestartRequirement GetRestartRequirement(ConfigurationChangeSet changeSet) =>
            ConfigurationRestartRequirement.None;

        public Task RestartAsync(CancellationToken cancellationToken)
        {
            Calls.Add("restart");
            return Task.CompletedTask;
        }

        public Task<IReadOnlyDictionary<string, string?>> ReadbackAsync(
            ConfigurationChangeSet changeSet,
            CancellationToken cancellationToken)
        {
            Calls.Add("readback");
            IReadOnlyDictionary<string, string?> values = new Dictionary<string, string?>
            {
                [SettingKey] = ReadbackMatches ? changeSet.Changes[0].RequestedValue : "different"
            };
            return Task.FromResult(values);
        }

        public Task<ConfigurationValidationResult> CheckHealthAsync(
            CancellationToken cancellationToken)
        {
            Calls.Add("health");
            return Task.FromResult(ConfigurationValidationResult.Success("Healthy."));
        }

        public Task<ConfigurationValidationResult> SmokeTestAsync(
            ConfigurationChangeSet changeSet,
            CancellationToken cancellationToken)
        {
            Calls.Add("smoke");
            return Task.FromResult(ConfigurationValidationResult.Success("Smoke test passed."));
        }

        public Task RollbackAsync(
            ConfigurationBackup backup,
            CancellationToken cancellationToken)
        {
            Calls.Add("rollback");
            RollbackCalled = true;
            return Task.CompletedTask;
        }
    }
}
