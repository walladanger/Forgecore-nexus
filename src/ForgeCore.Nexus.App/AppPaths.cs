using System.Globalization;

namespace ForgeCore.Nexus.App;

internal static class AppPaths
{
    public const string ApplicationName = "ForgeCore Nexus";
    public const string Version = "0.5.1";
    public const string VersionedName = "ForgeCore-Nexus-0.5.1";

    private static readonly Lazy<string> DebugRootValue = new(ResolveDebugRoot);
    private static readonly Lazy<string> DataRootValue = new(ResolveDataRoot);

    public static string DebugRoot => DebugRootValue.Value;
    public static string DataRoot => DataRootValue.Value;
    public static string ExportRoot => EnsureDirectory(Path.Combine(DebugRoot, "Exports"));
    public static string CrashRoot => EnsureDirectory(Path.Combine(DebugRoot, "Crashes"));
    public static string SessionId { get; } =
        DateTimeOffset.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) +
        "_pid" + Environment.ProcessId.ToString(CultureInfo.InvariantCulture);
    public static string SessionLogFilePath =>
        Path.Combine(DebugRoot, $"{VersionedName}_{SessionId}.log");

    private static string ResolveDebugRoot()
    {
        var configured = Environment.GetEnvironmentVariable("FORGECORE_NEXUS_DEBUG_ROOT");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return EnsureDirectory(Path.GetFullPath(configured));
        }

        if (OperatingSystem.IsWindows() && Directory.Exists(@"D:\"))
        {
            try
            {
                return EnsureDirectory(Path.Combine(@"D:\DEBUGGING LOGS", VersionedName));
            }
            catch (UnauthorizedAccessException)
            {
                // Continue to the per-user fallback below.
            }
            catch (IOException)
            {
                // Continue to the per-user fallback below.
            }
        }

        try
        {
            return EnsureDirectory(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                VersionedName,
                "Debugging-Logs"));
        }
        catch (UnauthorizedAccessException)
        {
            return EnsureDirectory(Path.Combine(Path.GetTempPath(), VersionedName, "Debugging-Logs"));
        }
        catch (IOException)
        {
            return EnsureDirectory(Path.Combine(Path.GetTempPath(), VersionedName, "Debugging-Logs"));
        }
    }

    private static string ResolveDataRoot()
    {
        var configured = Environment.GetEnvironmentVariable("FORGECORE_NEXUS_DATA_ROOT");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return EnsureDirectory(Path.GetFullPath(configured));
        }

        return EnsureDirectory(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            VersionedName,
            "Data"));
    }

    private static string EnsureDirectory(string path)
    {
        Directory.CreateDirectory(path);
        return path;
    }
}
