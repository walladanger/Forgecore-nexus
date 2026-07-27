namespace ForgeCore.Nexus.Configuration;

public static class ConfigurationSafetyPolicy
{
    public static readonly IReadOnlySet<string> EarlyPhaseBlockedCategories =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "gpu-voltage",
            "gpu-clock",
            "fan-curve",
            "bios",
            "firmware",
            "driver",
            "cpu-voltage",
            "memory-timing",
            "os-security"
        };
}
