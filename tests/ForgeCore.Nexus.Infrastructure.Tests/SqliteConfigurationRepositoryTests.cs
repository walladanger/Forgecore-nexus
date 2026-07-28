using ForgeCore.Nexus.Contracts;
using ForgeCore.Nexus.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace ForgeCore.Nexus.Infrastructure.Tests;

public sealed class SqliteConfigurationRepositoryTests
{
    [Fact]
    public async Task Audit_events_and_profiles_round_trip_through_SQLite()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "forgecore-nexus-configuration-repository-tests",
            Guid.NewGuid().ToString("N"));
        var databasePath = Path.Combine(directory, "nexus.db");

        try
        {
            var repository = new SqliteConfigurationRepository(databasePath);
            await repository.InitializeAsync();
            var changeSetId = Guid.NewGuid();
            var auditEvent = new ConfigurationAuditEvent(
                Guid.NewGuid(),
                changeSetId,
                "nexus-sandbox",
                ConfigurationTransactionStage.Preflight,
                ConfigurationChangeState.Requested,
                "Preflight passed.",
                DateTimeOffset.UtcNow);
            await repository.AppendAsync(auditEvent);

            var storedEvent = Assert.Single(await repository.ReadAsync(changeSetId));
            Assert.Equal(auditEvent.Id, storedEvent.Id);
            Assert.Equal(auditEvent.Stage, storedEvent.Stage);
            Assert.Equal(auditEvent.State, storedEvent.State);

            var now = DateTimeOffset.UtcNow;
            var profile = new ConfigurationProfile(
                Guid.NewGuid(),
                "Local 3090",
                "nexus-sandbox",
                new Dictionary<string, string>
                {
                    ["runtime.context-target"] = "32768",
                    ["runtime.selected-model"] = "test-model"
                },
                now,
                now);
            await repository.SaveAsync(profile);

            var storedProfile = Assert.IsType<ConfigurationProfile>(
                await repository.GetAsync(profile.Id));
            Assert.Equal(profile.Name, storedProfile.Name);
            Assert.Equal("32768", storedProfile.Settings["runtime.context-target"]);
            Assert.Single(await repository.ListAsync());
            Assert.True(await repository.DeleteAsync(profile.Id));
            Assert.Empty(await repository.ListAsync());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Profile_store_rejects_secret_like_keys()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "forgecore-nexus-configuration-repository-tests",
            Guid.NewGuid().ToString("N"));
        try
        {
            var repository = new SqliteConfigurationRepository(Path.Combine(directory, "nexus.db"));
            await repository.InitializeAsync();
            var now = DateTimeOffset.UtcNow;
            var profile = new ConfigurationProfile(
                Guid.NewGuid(),
                "Unsafe",
                "nexus-sandbox",
                new Dictionary<string, string> { ["endpoint"] = "github_pat_not-a-real-token" },
                now,
                now);

            await Assert.ThrowsAsync<InvalidOperationException>(() => repository.SaveAsync(profile));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
