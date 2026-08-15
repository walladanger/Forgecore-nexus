using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Threading;
using ForgeCore.Nexus.Contracts;

namespace ForgeCore.Nexus.App;

public sealed class RuntimeControlViewModel(IRuntimeDiscoveryProvider ollamaDiscovery) : ObservableObject, IDisposable
{
    private Process? _managedOllama;
    private bool _isBusy;
    private string _status = "Runtime discovery has not run yet.";

    public ObservableCollection<RuntimeEntryViewModel> Runtimes { get; } = [];
    public bool IsBusy { get => _isBusy; private set => SetProperty(ref _isBusy, value); }
    public string Status { get => _status; private set => SetProperty(ref _status, value); }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        IsBusy = true;
        try
        {
            var ollama = await ollamaDiscovery.DiscoverAsync(cancellationToken);
            var discovered = new List<RuntimeEntryViewModel>
            {
                new("ollama", "Ollama", ollama.IsInstalled, ollama.IsRunning, ollama.IsApiAvailable,
                    ollama.Version, ollama.Endpoint?.ToString(), string.Join(", ", ollama.ActiveModels), ollama.Status,
                    CanStart: FindOnPath("ollama.exe", "ollama") is not null, CanStop: _managedOllama is { HasExited: false }),
                DiscoverExecutable("llama-cpp", "llama.cpp / llama-server", "llama-server.exe", "llama-server"),
                DiscoverExecutable("vllm", "vLLM", "vllm.exe", "vllm"),
                DiscoverExecutable("lm-studio", "LM Studio", "LM Studio.exe", "lmstudio"),
                new("openai-compatible", "OpenAI-compatible endpoint", false, false, false, null,
                    Environment.GetEnvironmentVariable("OPENAI_BASE_URL"), string.Empty,
                    string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OPENAI_BASE_URL"))
                        ? "No OPENAI_BASE_URL configured" : "Endpoint configured; active probing is disabled for safety", false, false)
            };

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                Runtimes.Clear();
                foreach (var item in discovered) Runtimes.Add(item);
                Status = $"Checked {discovered.Count} runtime targets at {DateTimeOffset.Now:t}.";
            });
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task StartAsync(RuntimeEntryViewModel runtime, CancellationToken cancellationToken = default)
    {
        if (runtime.Id != "ollama")
        {
            Status = $"{runtime.DisplayName} is discovery-only in 0.5.1; ForgeCore will not guess launch arguments.";
            return;
        }
        if (_managedOllama is { HasExited: false })
        {
            Status = "The ForgeCore-managed Ollama process is already running.";
            return;
        }

        var executable = FindOnPath("ollama.exe", "ollama") ?? throw new FileNotFoundException("Ollama executable was not found.");
        _managedOllama = Process.Start(new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            ArgumentList = { "serve" }
        });
        Status = "Ollama was started by ForgeCore. Stop and restart are now available for this managed process.";
        await Task.Delay(700, cancellationToken);
        await RefreshAsync(cancellationToken);
    }

    public async Task StopAsync(RuntimeEntryViewModel runtime, CancellationToken cancellationToken = default)
    {
        if (runtime.Id != "ollama" || _managedOllama is not { HasExited: false } process)
        {
            Status = "ForgeCore only stops runtime processes that it started in this session.";
            return;
        }
        process.Kill(entireProcessTree: true);
        await process.WaitForExitAsync(cancellationToken);
        process.Dispose();
        _managedOllama = null;
        Status = "ForgeCore-managed Ollama process stopped.";
        await RefreshAsync(cancellationToken);
    }

    public async Task RestartAsync(RuntimeEntryViewModel runtime, CancellationToken cancellationToken = default)
    {
        if (_managedOllama is { HasExited: false })
        {
            await StopAsync(runtime, cancellationToken);
        }
        await StartAsync(runtime, cancellationToken);
    }

    private static RuntimeEntryViewModel DiscoverExecutable(string id, string name, params string[] names)
    {
        var path = FindOnPath(names);
        var processes = names.Select(Path.GetFileNameWithoutExtension).Distinct(StringComparer.OrdinalIgnoreCase)
            .SelectMany(Process.GetProcessesByName).ToList();
        try
        {
            return new RuntimeEntryViewModel(id, name, path is not null, processes.Count > 0, false, null, null, string.Empty,
                path is null ? "Not detected" : processes.Count > 0 ? $"Running · {path}" : $"Installed · {path}", false, false);
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }
    }

    private static string? FindOnPath(params string[] names)
    {
        var paths = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var path in paths)
        foreach (var name in names)
        {
            var candidate = Path.Combine(path, name);
            if (File.Exists(candidate)) return candidate;
        }
        if (OperatingSystem.IsWindows() && names.Contains("ollama.exe", StringComparer.OrdinalIgnoreCase))
        {
            var candidate = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Ollama", "ollama.exe");
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    public void Dispose()
    {
        _managedOllama?.Dispose();
        _managedOllama = null;
    }
}

public sealed record RuntimeEntryViewModel(
    string Id, string DisplayName, bool IsInstalled, bool IsRunning, bool IsApiAvailable,
    string? Version, string? Endpoint, string ActiveModels, string Status, bool CanStart, bool CanStop)
{
    public string State => IsApiAvailable ? "API READY" : IsRunning ? "RUNNING" : IsInstalled ? "INSTALLED" : "NOT INSTALLED";
    public string VersionDisplay => string.IsNullOrWhiteSpace(Version) ? "Version unavailable" : $"Version {Version}";
    public bool CanRestart => CanStop;
}
