using ForgeCore.Nexus.Contracts;

namespace ForgeCore.Nexus.App;

public sealed record HardwarePropertyViewModel(string Name, string Value);

public sealed record HardwareDeviceViewModel(
    Guid Id,
    string Name,
    string Vendor,
    string Kind,
    string StableId,
    IReadOnlyList<HardwarePropertyViewModel> Properties)
{
    public static HardwareDeviceViewModel FromDevice(HardwareDevice device)
    {
        var properties = (device.Properties ?? new Dictionary<string, string>())
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Select(pair => new HardwarePropertyViewModel(FriendlyName(pair.Key), FriendlyValue(pair.Key, pair.Value)))
            .ToList();
        return new HardwareDeviceViewModel(
            device.Identity.Id,
            device.Identity.DisplayName,
            device.Identity.Vendor,
            device.Kind.ToString(),
            device.Identity.StableId,
            properties);
    }

    private static string FriendlyName(string value)
    {
        var result = new System.Text.StringBuilder();
        foreach (var character in value)
        {
            if (char.IsUpper(character) && result.Length > 0)
            {
                result.Append(' ');
            }
            result.Append(character);
        }
        return result.ToString().Replace("Pci", "PCI", StringComparison.OrdinalIgnoreCase)
            .Replace("Vram", "VRAM", StringComparison.OrdinalIgnoreCase);
    }

    private static string FriendlyValue(string key, string value)
    {
        if (key.EndsWith("Bytes", StringComparison.OrdinalIgnoreCase) && ulong.TryParse(value, out var bytes))
        {
            return $"{bytes / 1_073_741_824d:0.##} GiB";
        }
        if (key.EndsWith("MiB", StringComparison.OrdinalIgnoreCase) && double.TryParse(value, out var mib))
        {
            return $"{mib / 1024d:0.##} GiB ({mib:0} MiB)";
        }
        return value;
    }
}
