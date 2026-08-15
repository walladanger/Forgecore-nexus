using System.Globalization;
using System.IO.Compression;
using System.Text;
using Microsoft.Extensions.Logging;

namespace ForgeCore.Nexus.App.Diagnostics;

public sealed class DiagnosticBundleExporter(ILogger<DiagnosticBundleExporter> logger)
{
    private static readonly Action<ILogger, string, int, Exception?> LogBundleExported =
        LoggerMessage.Define<string, int>(
            LogLevel.Information,
            new EventId(2000, nameof(LogBundleExported)),
            "Diagnostic bundle exported to {Destination} with {LogCount} log files.");

    public Task<string> ExportAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var timestamp = DateTimeOffset.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        var destination = Path.Combine(
            AppPaths.ExportRoot,
            $"{AppPaths.VersionedName}-Diagnostics-{timestamp}.zip");

        using var archive = ZipFile.Open(destination, ZipArchiveMode.Create);
        var included = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(AppPaths.DebugRoot, "*.log", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (file.StartsWith(AppPaths.ExportRoot, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var entryName = Path.Combine("Logs", Path.GetRelativePath(AppPaths.DebugRoot, file));
            archive.CreateEntryFromFile(file, entryName, CompressionLevel.Optimal);
            included.Add(file);
        }

        var manifest = archive.CreateEntry("Diagnostic-Manifest.txt", CompressionLevel.Optimal);
        using (var writer = new StreamWriter(manifest.Open(), new UTF8Encoding(false)))
        {
            writer.WriteLine($"Application: {AppPaths.VersionedName}");
            writer.WriteLine($"Created: {DateTimeOffset.UtcNow:O}");
            writer.WriteLine($"Session: {AppPaths.SessionId}");
            writer.WriteLine($"OS: {System.Runtime.InteropServices.RuntimeInformation.OSDescription}");
            writer.WriteLine($"Framework: {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}");
            writer.WriteLine($"Process architecture: {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}");
            writer.WriteLine($"Machine: {Environment.MachineName}");
            writer.WriteLine($"Processor count: {Environment.ProcessorCount.ToString(CultureInfo.InvariantCulture)}");
            writer.WriteLine($"Base directory: {AppContext.BaseDirectory}");
            writer.WriteLine($"Data directory: {AppPaths.DataRoot}");
            writer.WriteLine($"Debug directory: {AppPaths.DebugRoot}");
            writer.WriteLine($"Included log files: {included.Count.ToString(CultureInfo.InvariantCulture)}");
        }

        LogBundleExported(logger, destination, included.Count, null);
        return Task.FromResult(destination);
    }
}
