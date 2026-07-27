using System.Diagnostics;
using ForgeCore.Nexus.Contracts;

namespace ForgeCore.Nexus.Agent.Codex;

/// <summary>Discovers the Codex CLI and configuration location without reading configuration secrets.</summary>
public sealed class CodexDiscoveryProvider : IAgentDiscoveryProvider, IAgentAdapter
{
    public string Id => "codex";

    public async Task<AdapterHealth> CheckHealthAsync(CancellationToken cancellationToken)
    {
        var discovery = await DiscoverAsync(cancellationToken).ConfigureAwait(false);
        return new AdapterHealth(discovery.IsInstalled, discovery.Status, discovery.CheckedAt);
    }

    public async Task<AgentDiscovery> DiscoverAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var checkedAt = DateTimeOffset.UtcNow;
        var executable = FindExecutable();
        var configurationPath = ResolveConfigurationPath();
        string? version = null;
        var status = "Not detected";

        if (executable is not null)
        {
            try
            {
                version = await ReadVersionAsync(executable, cancellationToken).ConfigureAwait(false);
                status = string.IsNullOrWhiteSpace(version)
                    ? "Installed; version unavailable"
                    : $"Installed · {version}";
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                status = "Installed; version check failed";
            }
        }

        if (File.Exists(configurationPath))
        {
            status += " · configuration found";
        }

        return new AgentDiscovery(
            Id,
            "OpenAI Codex",
            executable is not null,
            executable,
            version,
            File.Exists(configurationPath) ? configurationPath : null,
            status,
            checkedAt);
    }

    private static async Task<string?> ReadVersionAsync(string executable, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        if (OperatingSystem.IsWindows() &&
            string.Equals(Path.GetExtension(executable), ".cmd", StringComparison.OrdinalIgnoreCase))
        {
            startInfo.FileName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe";
            startInfo.ArgumentList.Add("/d");
            startInfo.ArgumentList.Add("/c");
            startInfo.ArgumentList.Add($"\"{executable}\" --version");
        }
        else
        {
            startInfo.FileName = executable;
            startInfo.ArgumentList.Add("--version");
        }

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
        {
            return null;
        }

        try
        {
            var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            var output = await outputTask.ConfigureAwait(false);
            var error = await errorTask.ConfigureAwait(false);
            var result = string.IsNullOrWhiteSpace(output) ? error : output;
            return result.Trim();
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            throw;
        }
    }

    private static string? FindExecutable()
    {
        string[] executableNames = OperatingSystem.IsWindows()
            ? ["codex.exe", "codex.cmd"]
            : ["codex"];
        foreach (var path in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
                     .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            foreach (var executableName in executableNames)
            {
                var candidate = Path.Combine(path, executableName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private static string ResolveConfigurationPath()
    {
        var configuredHome = Environment.GetEnvironmentVariable("CODEX_HOME");
        var codexHome = string.IsNullOrWhiteSpace(configuredHome)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex")
            : configuredHome;
        return Path.Combine(codexHome, "config.toml");
    }
}
