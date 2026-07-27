using ForgeCore.Nexus.Configuration;
using ForgeCore.Nexus.Contracts;
using Xunit;

namespace ForgeCore.Nexus.Configuration.Tests;

public sealed class ConfigurationStateTests
{
    [Fact]
    public void State_enum_contains_the_required_verified_lifecycle()
    {
        string[] expected =
        [
            "Requested", "Saved", "Effective", "Verified", "Unsupported",
            "Unknown", "Failed", "RolledBack"
        ];

        Assert.Equal(expected, Enum.GetNames<ConfigurationChangeState>());
    }

    [Theory]
    [InlineData("gpu-voltage")]
    [InlineData("firmware")]
    [InlineData("os-security")]
    public void Early_phase_policy_blocks_unsafe_categories(string category) =>
        Assert.Contains(category, ConfigurationSafetyPolicy.EarlyPhaseBlockedCategories);
}
