using System.Collections.ObjectModel;
using Avalonia.Threading;
using ForgeCore.Nexus.App.Diagnostics;
using ForgeCore.Nexus.Benchmarks;
using ForgeCore.Nexus.Contracts;
using ForgeCore.Nexus.Infrastructure;
using ForgeCore.Nexus.Telemetry;
using Microsoft.Extensions.Logging;

namespace ForgeCore.Nexus.App;

public sealed class MainViewModel(
    TelemetrySamplingService samplingService,
    IHardwareInventoryProvider inventoryProvider,
    ITelemetryCatalogProvider catalogProvider,
    ResilientTelemetryProvider resilientProvider,
    IRuntimeDiscoveryProvider runtimeDiscoveryProvider,
    IAgentDiscoveryProvider agentDiscoveryProvider,
    SqliteTelemetryRepository repository,
    SqliteConfigurationRepository configurationRepository,
    TelemetryCsvExporter csvExporter,
    DiagnosticBundleExporter diagnosticBundleExporter,
    ILogger<MainViewModel> logger) : ObservableObject, IDisposable
{
    private static readonly Action<ILogger, Exception?> LogCsvExportFailed =
        LoggerMessage.Define(
            LogLevel.Error,
            new EventId(1, nameof(LogCsvExportFailed)),
            "Telemetry CSV export failed.");

    private static readonly Action<ILogger, Exception?> LogSamplingStopped =
        LoggerMessage.Define(
            LogLevel.Information,
            new EventId(2, nameof(LogSamplingStopped)),
            "Telemetry sampling stopped normally.");

    private static readonly Action<ILogger, Exception?> LogSamplingFailed =
        LoggerMessage.Define(
            LogLevel.Error,
            new EventId(3, nameof(LogSamplingFailed)),
            "Telemetry initialization or sampling failed.");

    private static readonly Action<ILogger, Exception?> LogDiagnosticBundleFailed =
        LoggerMessage.Define(
            LogLevel.Error,
            new EventId(4, nameof(LogDiagnosticBundleFailed)),
            "Diagnostic bundle export failed.");

    private static readonly Action<ILogger, string, string, Exception?> LogTelemetryInitializing =
        LoggerMessage.Define<string, string>(
            LogLevel.Information,
            new EventId(5, nameof(LogTelemetryInitializing)),
            "Telemetry initialization starting. DataPath={DataPath}; LogPath={LogPath}.");

    private static readonly Action<ILogger, int, int, bool, bool, Exception?> LogDiscoveryCompleted =
        LoggerMessage.Define<int, int, bool, bool>(
            LogLevel.Information,
            new EventId(6, nameof(LogDiscoveryCompleted)),
            "Discovery completed. HardwareDevices={HardwareCount}; MetricDescriptors={MetricCount}; RuntimeAvailable={RuntimeAvailable}; AgentAvailable={AgentAvailable}.");

    private readonly CancellationTokenSource _stopping = new();
    private readonly Dictionary<Guid, HardwareDevice> _devices = [];
    private readonly Dictionary<Guid, MetricDescriptor> _descriptors = [];
    private readonly string _versionedApplicationName = AppPaths.VersionedName;
    private readonly string _logDirectory = AppPaths.DebugRoot;
    private readonly string _dataDirectory = AppPaths.DataRoot;
    private bool _started;
    private string _status = "Preparing read-only discovery…";
    private string _hardwareSummary = "Discovering hardware…";
    private string _ollamaStatus = "Discovering Ollama…";
    private string _codexStatus = "Discovering Codex…";
    private string _providerStatus = "Providers starting…";
    private MetricCardViewModel? _selectedCard;

    public ObservableCollection<MetricCardViewModel> Cards { get; } = [];
    public ObservableCollection<MetricGroupViewModel> Groups { get; } = [];
    public IReadOnlyList<BenchmarkFamilyViewModel> BenchmarkFamilies { get; } =
        ForgeCoreBenchmarkPack.Families.Select(BenchmarkFamilyViewModel.FromFamily).ToList();
    public string VersionedApplicationName => _versionedApplicationName;
    public string LogDirectory => _logDirectory;
    public string DataDirectory => _dataDirectory;

    public string Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    public string HardwareSummary
    {
        get => _hardwareSummary;
        private set => SetProperty(ref _hardwareSummary, value);
    }

    public string OllamaStatus
    {
        get => _ollamaStatus;
        private set => SetProperty(ref _ollamaStatus, value);
    }

    public string CodexStatus
    {
        get => _codexStatus;
        private set => SetProperty(ref _codexStatus, value);
    }

    public string ProviderStatus
    {
        get => _providerStatus;
        private set => SetProperty(ref _providerStatus, value);
    }

    public MetricCardViewModel? SelectedCard
    {
        get => _selectedCard;
        private set
        {
            if (SetProperty(ref _selectedCard, value))
            {
                OnPropertyChanged(nameof(HasSelectedCard));
            }
        }
    }

    public bool HasSelectedCard => SelectedCard is not null;

    public Task StartAsync()
    {
        if (_started)
        {
            return Task.CompletedTask;
        }

        _started = true;
        return RunAsync(_stopping.Token);
    }

    public async Task ExportCsvAsync()
    {
        try
        {
            var directory = Directory.CreateDirectory(Path.Combine(AppPaths.ExportRoot, "Telemetry")).FullName;
            var path = await csvExporter.ExportAsync(directory, _stopping.Token).ConfigureAwait(false);
            await Dispatcher.UIThread.InvokeAsync(() => Status = $"CSV exported: {path}");
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            // Application shutdown.
        }
        catch (Exception exception)
        {
            LogCsvExportFailed(logger, exception);
            await Dispatcher.UIThread.InvokeAsync(() => Status = $"CSV export failed: {exception.Message}");
        }
    }

    public async Task ExportDiagnosticBundleAsync()
    {
        try
        {
            var path = await diagnosticBundleExporter.ExportAsync(_stopping.Token).ConfigureAwait(false);
            await Dispatcher.UIThread.InvokeAsync(() => Status = $"Diagnostic bundle exported: {path}");
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            // Application shutdown.
        }
        catch (Exception exception)
        {
            LogDiagnosticBundleFailed(logger, exception);
            await Dispatcher.UIThread.InvokeAsync(() => Status = $"Diagnostic export failed: {exception.Message}");
        }
    }

    public void SelectCard(MetricCardViewModel card) => SelectedCard = card;

    public void CloseCardDetails() => SelectedCard = null;

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            LogTelemetryInitializing(logger, AppPaths.DataRoot, AppPaths.DebugRoot, null);
            await repository.InitializeAsync(cancellationToken).ConfigureAwait(false);
            await configurationRepository.InitializeAsync(cancellationToken).ConfigureAwait(false);
            var hardwareTask = inventoryProvider.DiscoverAsync(cancellationToken);
            var descriptorsTask = catalogProvider.DiscoverMetricsAsync(cancellationToken);
            var runtimeTask = runtimeDiscoveryProvider.DiscoverAsync(cancellationToken);
            var agentTask = agentDiscoveryProvider.DiscoverAsync(cancellationToken);

            await Task.WhenAll(hardwareTask, descriptorsTask, runtimeTask, agentTask).ConfigureAwait(false);
            var hardware = await hardwareTask.ConfigureAwait(false);
            var descriptors = await descriptorsTask.ConfigureAwait(false);
            var runtime = await runtimeTask.ConfigureAwait(false);
            var agent = await agentTask.ConfigureAwait(false);
            LogDiscoveryCompleted(
                logger,
                hardware.Count,
                descriptors.Count,
                runtime.IsApiAvailable,
                agent.IsInstalled,
                null);

            foreach (var device in hardware)
            {
                _devices[device.Identity.Id] = device;
            }

            foreach (var descriptor in descriptors)
            {
                _descriptors[descriptor.Id] = descriptor;
            }

            await repository.UpsertCatalogAsync(
                hardware.Select(device => device.Identity),
                descriptors,
                cancellationToken).ConfigureAwait(false);

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                var cpuCount = hardware.Count(device => device.Kind == HardwareDeviceKind.Cpu);
                var storageCount = hardware.Count(device => device.Kind == HardwareDeviceKind.Storage);
                var gpuCount = hardware.Count(device => device.Kind == HardwareDeviceKind.Gpu);
                HardwareSummary = $"{cpuCount} CPU · {gpuCount} GPU · {storageCount} storage volume(s)";
                OllamaStatus = runtime.Status +
                    (runtime.ActiveModels.Count == 0 ? string.Empty : $" · {string.Join(", ", runtime.ActiveModels)}");
                CodexStatus = agent.Status;
                Status = "Read-only telemetry active · samples saved to SQLite";
                UpdateProviderStatus();
            });

            var request = TelemetryRequest.Every(TimeSpan.FromSeconds(1));
            await foreach (var samples in samplingService.StreamAsync(request, cancellationToken).ConfigureAwait(false))
            {
                if (samples.Count > 0)
                {
                    await repository.SaveSamplesAsync(samples, cancellationToken).ConfigureAwait(false);
                    await Dispatcher.UIThread.InvokeAsync(() => UpdateCards(samples));
                }
                else
                {
                    await Dispatcher.UIThread.InvokeAsync(UpdateProviderStatus);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            LogSamplingStopped(logger, null);
        }
        catch (Exception exception)
        {
            LogSamplingFailed(logger, exception);
            await Dispatcher.UIThread.InvokeAsync(() => Status = $"Telemetry unavailable: {exception.Message}");
        }
    }

    private void UpdateCards(IEnumerable<MetricSample> samples)
    {
        foreach (var sample in samples)
        {
            if (!_descriptors.TryGetValue(sample.DescriptorId, out var descriptor))
            {
                continue;
            }

            var card = Cards.FirstOrDefault(
                candidate => candidate.DescriptorId == sample.DescriptorId && candidate.DeviceId == sample.DeviceId);
            if (card is null)
            {
                var deviceName = _devices.TryGetValue(sample.DeviceId, out var device)
                    ? device.Identity.DisplayName
                    : sample.DeviceId.ToString("D");
                card = new MetricCardViewModel(
                    descriptor.Id,
                    sample.DeviceId,
                    descriptor.Key,
                    descriptor.DisplayName,
                    deviceName,
                    descriptor.Unit,
                    CategoryFor(descriptor.Key),
                    AccentFor(descriptor.Key),
                    PlainEnglishFor(descriptor.Key),
                    WhyItMattersFor(descriptor.Key));
                Cards.Add(card);
            }

            card.Update(sample.Value, sample.Timestamp, sample.Source);
        }

        UpdateGroups();
        UpdateProviderStatus();
    }

    private void UpdateGroups()
    {
        var groupedCards = Cards
            .GroupBy(card => card.DescriptorId)
            .Select(group => group.OrderBy(card => card.DeviceName, StringComparer.OrdinalIgnoreCase).ToList())
            .Where(group => group.Count > 0)
            .OrderBy(group => group[0].Category, StringComparer.Ordinal)
            .ThenBy(group => group[0].Label, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var cards in groupedCards)
        {
            var first = cards[0];
            var group = Groups.FirstOrDefault(candidate => candidate.DescriptorId == first.DescriptorId);
            if (group is null)
            {
                group = new MetricGroupViewModel(
                    first.DescriptorId,
                    first.Key,
                    first.Label,
                    first.Unit,
                    first.Category,
                    first.Accent,
                    first.PlainEnglish);
                Groups.Add(group);
            }

            group.Refresh(cards);
        }
    }

    private void UpdateProviderStatus()
    {
        var statuses = resilientProvider.ProviderStatuses;
        var unavailable = statuses.Where(status => !status.IsAvailable).ToList();
        ProviderStatus = unavailable.Count == 0
            ? $"{statuses.Count} telemetry provider(s) healthy"
            : string.Join(" · ", unavailable.Select(status => $"{status.ProviderName}: {status.Message}"));
    }

    public void Dispose()
    {
        _stopping.Cancel();
        _stopping.Dispose();
    }

    private static string CategoryFor(string key)
    {
        if (key.Contains("ram", StringComparison.Ordinal) || key.Contains("vram", StringComparison.Ordinal) ||
            key.Contains("memory", StringComparison.Ordinal))
        {
            return "Memory";
        }

        if (key.StartsWith("gpu.", StringComparison.Ordinal) || key.StartsWith("cpu.", StringComparison.Ordinal))
        {
            return "Compute";
        }

        if (key.Contains("power", StringComparison.Ordinal) || key.Contains("watt", StringComparison.Ordinal))
        {
            return "Power";
        }

        if (key.Contains("request", StringComparison.Ordinal) || key.Contains("token", StringComparison.Ordinal))
        {
            return "LLM service";
        }

        return "System";
    }

    private static string AccentFor(string key) =>
        CategoryFor(key) switch
        {
            "Compute" => "#26E0F3",
            "Memory" => "#F59E0B",
            "Power" => "#D946EF",
            "LLM service" => "#62D6A5",
            _ => "#93C5FD"
        };

    private static string PlainEnglishFor(string key) =>
        key switch
        {
            "cpu.utilization" => "How much of the processor is busy right now.",
            "ram.utilization" => "How much system memory is currently in use.",
            "ram.used" => "How many GiB of system memory are being used.",
            "ram.available" => "How many GiB of system memory are still free.",
            "gpu.utilization" => "How busy each graphics card is.",
            "gpu.vram.used" => "How much memory on each graphics card is occupied.",
            "gpu.vram.total" => "The total memory available on each graphics card.",
            "gpu.vram.utilization" => "The percent of graphics-card memory currently in use.",
            "gpu.temperature" => "How hot each graphics card is running.",
            "gpu.clock.graphics" => "The current core clock speed for each graphics card.",
            "gpu.clock.memory" => "The current memory clock speed for each graphics card.",
            "gpu.power" => "How many watts each graphics card is drawing.",
            "gpu.pcie.generation" => "The PCIe generation currently negotiated with the motherboard.",
            "gpu.pcie.width" => "How many PCIe lanes the graphics card is currently using.",
            _ => "A live measurement collected by a ForgeCore telemetry provider."
        };

    private static string WhyItMattersFor(string key)
    {
        if (key.StartsWith("gpu.", StringComparison.Ordinal))
        {
            return "For dual 3090 setups, compare the overlaid device lines to spot imbalance, throttling, or a card sitting idle.";
        }

        if (key.StartsWith("cpu.", StringComparison.Ordinal))
        {
            return "High CPU load during model work can mean the GPU is waiting on preprocessing, disk, networking, or tool execution.";
        }

        if (key.Contains("ram", StringComparison.Ordinal) || key.Contains("memory", StringComparison.Ordinal))
        {
            return "Memory pressure can force paging and make local model workflows feel slow even when the GPU looks healthy.";
        }

        if (key.Contains("power", StringComparison.Ordinal))
        {
            return "Power draw helps explain heat, efficiency, and whether a benchmark is actually pushing the hardware.";
        }

        return "Use the trend more than a single instant value; spikes and drops usually explain the interesting part.";
    }
}
