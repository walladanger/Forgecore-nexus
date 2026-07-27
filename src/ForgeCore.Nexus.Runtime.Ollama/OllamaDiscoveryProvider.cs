using System.Diagnostics;
using System.Text.Json;
using ForgeCore.Nexus.Contracts;

namespace ForgeCore.Nexus.Runtime.Ollama;

/// <summary>Discovers Ollama through read-only process inspection and GET API requests.</summary>
public sealed class OllamaDiscoveryProvider : IRuntimeDiscoveryProvider, IRuntimeAdapter, IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly Uri _endpoint;

    public OllamaDiscoveryProvider(HttpClient? httpClient = null, Uri? endpoint = null)
    {
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        _endpoint = endpoint ?? ResolveEndpoint();
    }

    public string Id => "ollama";

    public async Task<AdapterHealth> CheckHealthAsync(CancellationToken cancellationToken)
    {
        var discovery = await DiscoverAsync(cancellationToken).ConfigureAwait(false);
        return new AdapterHealth(discovery.IsApiAvailable, discovery.Status, discovery.CheckedAt);
    }

    public async Task<RuntimeDiscovery> DiscoverAsync(CancellationToken cancellationToken)
    {
        var checkedAt = DateTimeOffset.UtcNow;
        var executable = FindExecutable();
        var isInstalled = executable is not null;
        var isRunning = IsProcessRunning("ollama");
        string? version = null;
        var activeModels = new List<string>();
        var apiAvailable = false;
        string status;

        try
        {
            using var versionDocument = await GetJsonAsync("api/version", cancellationToken).ConfigureAwait(false);
            apiAvailable = true;
            version = versionDocument.RootElement.TryGetProperty("version", out var versionElement)
                ? versionElement.GetString()
                : null;

            using var processDocument = await GetJsonAsync("api/ps", cancellationToken).ConfigureAwait(false);
            if (processDocument.RootElement.TryGetProperty("models", out var modelsElement) &&
                modelsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var model in modelsElement.EnumerateArray())
                {
                    if (model.TryGetProperty("name", out var nameElement) &&
                        nameElement.GetString() is { Length: > 0 } name)
                    {
                        activeModels.Add(name);
                    }
                }
            }

            status = activeModels.Count == 0
                ? "API available; no model currently loaded"
                : $"API available; {activeModels.Count} active model(s)";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            status = isRunning
                ? "Process detected; API unavailable"
                : isInstalled
                    ? "Installed; not currently running"
                    : "Not detected";
        }

        return new RuntimeDiscovery(
            Id,
            "Ollama",
            isInstalled || isRunning || apiAvailable,
            isRunning,
            apiAvailable,
            version,
            _endpoint,
            activeModels,
            status,
            checkedAt);
    }

    private async Task<JsonDocument> GetJsonAsync(string relativePath, CancellationToken cancellationToken)
    {
        var uri = new Uri(_endpoint, relativePath);
        using var response = await _httpClient.GetAsync(uri, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private static bool IsProcessRunning(string processName)
    {
        var processes = Process.GetProcessesByName(processName);
        try
        {
            return processes.Length > 0;
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }

    private static string? FindExecutable()
    {
        var executableName = OperatingSystem.IsWindows() ? "ollama.exe" : "ollama";
        foreach (var path in EnumerateSearchPaths())
        {
            var candidate = Path.Combine(path, executableName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        if (OperatingSystem.IsWindows())
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var candidate = Path.Combine(localAppData, "Programs", "Ollama", "ollama.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static IEnumerable<string> EnumerateSearchPaths() =>
        (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
        .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static Uri ResolveEndpoint()
    {
        var configured = Environment.GetEnvironmentVariable("OLLAMA_HOST");
        if (string.IsNullOrWhiteSpace(configured))
        {
            return new Uri("http://127.0.0.1:11434/");
        }

        var value = configured.Contains("://", StringComparison.Ordinal)
            ? configured
            : $"http://{configured}";
        value = value.EndsWith("/", StringComparison.Ordinal) ? value : $"{value}/";
        return Uri.TryCreate(value, UriKind.Absolute, out var endpoint)
            ? endpoint
            : new Uri("http://127.0.0.1:11434/");
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        GC.SuppressFinalize(this);
    }
}
