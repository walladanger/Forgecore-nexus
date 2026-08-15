using ForgeCore.Nexus.Core;
using Xunit;

namespace ForgeCore.Nexus.Core.Tests;

public sealed class NexusConstantsTests
{
    [Fact]
    public void Product_identity_is_ForgeCore_Nexus()
    {
        Assert.Equal("ForgeCore Nexus", NexusConstants.ProductName);
        Assert.Equal("ForgeCore-Nexus-0.5.0.db", NexusConstants.DatabaseFileName);
    }
}
