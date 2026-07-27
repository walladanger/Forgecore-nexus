namespace ForgeCore.Nexus.Core;

/// <summary>Maintains stable metric IDs, including IDs already persisted by the Phase 0 build.</summary>
public static class MetricIdentity
{
    private static readonly IReadOnlyDictionary<string, Guid> LegacyIds =
        new Dictionary<string, Guid>(StringComparer.Ordinal)
        {
            ["cpu.utilization"] = Guid.Parse("4a58465d-64a2-4a43-bd0c-f8f879d957cd"),
            ["ram.utilization"] = Guid.Parse("6876e300-4879-4f01-8e39-40e559924649"),
            ["gpu.utilization"] = Guid.Parse("34332514-a2d2-4a13-a443-e578864af7e9"),
            ["gpu.vram.utilization"] = Guid.Parse("304391b1-f1c5-477f-a6c8-915f088d9bba")
        };

    public static Guid ForKey(string key) =>
        LegacyIds.TryGetValue(key, out var id)
            ? id
            : StableIdentity.Create($"metric:{key}");
}
