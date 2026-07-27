using ForgeCore.Nexus.Contracts;

namespace ForgeCore.Nexus.Telemetry;

/// <summary>
/// Keeps healthy read-only providers running when a different provider is unavailable or fails.
/// </summary>
public sealed class ResilientTelemetryProvider(
    IReadOnlyList<ITelemetryProvider> telemetryProviders,
    IReadOnlyList<IHardwareInventoryProvider> inventoryProviders,
    IReadOnlyList<ITelemetryCatalogProvider> catalogProviders)
    : ITelemetryProvider, IHardwareInventoryProvider, ITelemetryCatalogProvider
{
    private readonly Dictionary<string, TelemetryProviderStatus> _statuses = new(StringComparer.Ordinal);
    private readonly object _statusLock = new();

    public string Name => "ForgeCore resilient telemetry";

    public IReadOnlyList<TelemetryProviderStatus> ProviderStatuses
    {
        get
        {
            lock (_statusLock)
            {
                return [.. _statuses.Values.OrderBy(status => status.ProviderName, StringComparer.Ordinal)];
            }
        }
    }

    public async Task<IReadOnlyList<MetricSample>> SampleAsync(
        TelemetryRequest request,
        CancellationToken cancellationToken)
    {
        var samples = new List<MetricSample>();
        foreach (var provider in telemetryProviders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                samples.AddRange(await provider.SampleAsync(request, cancellationToken).ConfigureAwait(false));
                SetStatus(provider.Name, true, "Sampling");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                SetStatus(provider.Name, false, exception.Message);
            }
        }

        return samples;
    }

    public async Task<IReadOnlyList<HardwareDevice>> DiscoverAsync(CancellationToken cancellationToken)
    {
        var devices = new Dictionary<Guid, HardwareDevice>();
        foreach (var provider in inventoryProviders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var providerName = ProviderName(provider);
            try
            {
                foreach (var device in await provider.DiscoverAsync(cancellationToken).ConfigureAwait(false))
                {
                    devices[device.Identity.Id] = device;
                }

                SetStatus(providerName, true, "Discovered");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                SetStatus(providerName, false, exception.Message);
            }
        }

        return [.. devices.Values];
    }

    public async Task<IReadOnlyList<MetricDescriptor>> DiscoverMetricsAsync(CancellationToken cancellationToken)
    {
        var descriptors = new Dictionary<Guid, MetricDescriptor>();
        foreach (var provider in catalogProviders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var providerName = ProviderName(provider);
            try
            {
                foreach (var descriptor in await provider.DiscoverMetricsAsync(cancellationToken).ConfigureAwait(false))
                {
                    descriptors[descriptor.Id] = descriptor;
                }

                SetStatus(providerName, true, "Catalog ready");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                SetStatus(providerName, false, exception.Message);
            }
        }

        return [.. descriptors.Values];
    }

    private static string ProviderName(object provider) =>
        provider is ITelemetryProvider telemetryProvider
            ? telemetryProvider.Name
            : provider.GetType().Name;

    private void SetStatus(string providerName, bool available, string message)
    {
        lock (_statusLock)
        {
            _statuses[providerName] = new TelemetryProviderStatus(
                providerName,
                available,
                message,
                DateTimeOffset.UtcNow);
        }
    }
}
