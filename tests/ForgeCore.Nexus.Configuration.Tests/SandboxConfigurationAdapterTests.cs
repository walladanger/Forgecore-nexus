using ForgeCore.Nexus.Contracts;
using Xunit;

namespace ForgeCore.Nexus.Configuration.Tests;

public sealed class SandboxConfigurationAdapterTests
{
    [Theory]
    [InlineData("runtime.local-endpoint")]
    [InlineData("Runtime.Local-Endpoint")]
    [InlineData("RUNTIME.LOCAL-ENDPOINT")]
    public async Task Non_loopback_endpoint_is_rejected_for_every_key_capitalisation(string key)
    {
        var directory = NewSandboxDirectory();
        try
        {
            var adapter = new SandboxConfigurationAdapter(directory);
            var handler = new SafeConfigurationTransactionHandler(
                [adapter],
                new InMemoryConfigurationAuditStore());
            var changeSet = new ConfigurationChangeSet(
                Guid.NewGuid(),
                SandboxConfigurationAdapter.AdapterId,
                [new ConfigurationChange(key, null, "http://198.51.100.10:11434")],
                DateTimeOffset.UtcNow);

            var result = await handler.ExecuteAsync(changeSet, CancellationToken.None);

            Assert.Equal(ConfigurationChangeState.Failed, result.State);
            Assert.False(File.Exists(adapter.StateFilePath));
        }
        finally
        {
            Cleanup(directory);
        }
    }

    [Fact]
    public async Task Differently_capitalised_key_still_applies_a_valid_value()
    {
        var directory = NewSandboxDirectory();
        try
        {
            var adapter = new SandboxConfigurationAdapter(directory);
            var handler = new SafeConfigurationTransactionHandler(
                [adapter],
                new InMemoryConfigurationAuditStore());
            var changeSet = new ConfigurationChangeSet(
                Guid.NewGuid(),
                SandboxConfigurationAdapter.AdapterId,
                [new ConfigurationChange("Runtime.Context-Target", null, "32768")],
                DateTimeOffset.UtcNow);

            var result = await handler.ExecuteAsync(changeSet, CancellationToken.None);

            Assert.Equal(ConfigurationChangeState.Verified, result.State);
            var readback = await adapter.ReadbackAsync(changeSet, CancellationToken.None);
            Assert.Equal("32768", readback[SandboxConfigurationAdapter.ContextTargetKey]);
        }
        finally
        {
            Cleanup(directory);
        }
    }

    [Fact]
    public async Task Out_of_range_context_target_is_rejected()
    {
        var directory = NewSandboxDirectory();
        try
        {
            var adapter = new SandboxConfigurationAdapter(directory);
            var changeSet = new ConfigurationChangeSet(
                Guid.NewGuid(),
                SandboxConfigurationAdapter.AdapterId,
                [new ConfigurationChange("RUNTIME.CONTEXT-TARGET", null, "1")],
                DateTimeOffset.UtcNow);

            var preflight = await adapter.PreflightAsync(changeSet, CancellationToken.None);

            Assert.False(preflight.Succeeded);
        }
        finally
        {
            Cleanup(directory);
        }
    }

    private static string NewSandboxDirectory() =>
        Path.Combine(
            Path.GetTempPath(),
            "forgecore-nexus-sandbox-adapter-tests",
            Guid.NewGuid().ToString("N"));

    private static void Cleanup(string directory)
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
