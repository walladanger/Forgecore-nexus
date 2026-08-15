using System.Text.Json;

namespace ForgeCore.Nexus.App;

internal sealed class DashboardLayoutSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    public int Columns { get; set; } = 2;
    public string Density { get; set; } = "Comfortable";
    public List<string> Order { get; set; } = [];
    public HashSet<string> Hidden { get; set; } = new(StringComparer.Ordinal);

    public static DashboardLayoutSettings Load()
    {
        var path = Path.Combine(AppPaths.DataRoot, "dashboard-layout.json");
        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize<DashboardLayoutSettings>(File.ReadAllText(path)) ?? new DashboardLayoutSettings()
                : new DashboardLayoutSettings();
        }
        catch (JsonException)
        {
            return new DashboardLayoutSettings();
        }
        catch (IOException)
        {
            return new DashboardLayoutSettings();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(AppPaths.DataRoot);
        var path = Path.Combine(AppPaths.DataRoot, "dashboard-layout.json");
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this, JsonOptions));
        File.Move(temporary, path, true);
    }
}
