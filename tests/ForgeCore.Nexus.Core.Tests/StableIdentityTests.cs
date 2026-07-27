using ForgeCore.Nexus.Core;
using Xunit;

namespace ForgeCore.Nexus.Core.Tests;

public sealed class StableIdentityTests
{
    [Fact]
    public void Stable_identity_is_deterministic_and_input_specific()
    {
        var first = StableIdentity.Create("nvidia:GPU-123");
        var repeat = StableIdentity.Create("nvidia:GPU-123");
        var different = StableIdentity.Create("nvidia:GPU-456");

        Assert.Equal(first, repeat);
        Assert.NotEqual(first, different);
    }

    [Fact]
    public void Phase_zero_metric_ids_are_preserved()
    {
        Assert.Equal(
            Guid.Parse("4a58465d-64a2-4a43-bd0c-f8f879d957cd"),
            MetricIdentity.ForKey("cpu.utilization"));
    }
}
