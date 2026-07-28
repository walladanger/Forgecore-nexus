using System.Collections.ObjectModel;
using Avalonia.Threading;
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

    private readonly CancellationTokenSource _stopping = new();
    private readonly Dictionary<Guid, HardwareDevice> _devices = [];
    private readonly Dictionary<Guid, MetricDescriptor> _descriptors = [];
    private bool _started;
    private string _status = "Preparing read-only discovery…";
    private string _hardwareSummary = "Discovering hardware…";
    private string _ollamaStatus = "Discovering Ollama…";
    private string _codexStatus = "Discovering Codex…";
    private string _providerStatus = "Providers starting…";

    public ObservableCollection<MetricCardViewModel> Cards { get; } = [];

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
            var directory = Path.Combine(AppContext.BaseDirectory, "data", "exports");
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

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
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
                    descriptor.Unit);
                Cards.Add(card);
            }

            card.Update(sample.Value, sample.Source);
        }

        UpdateProviderStatus();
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
}
