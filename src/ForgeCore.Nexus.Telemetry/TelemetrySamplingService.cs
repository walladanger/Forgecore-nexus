using System.Runtime.CompilerServices;
using ForgeCore.Nexus.Contracts;

namespace ForgeCore.Nexus.Telemetry;

public sealed class TelemetrySamplingService(ITelemetryProvider provider)
{
    public async IAsyncEnumerable<IReadOnlyList<MetricSample>> StreamAsync(
        TelemetryRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (request.Interval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(request), "Sampling interval must be greater than zero.");
        }

        while (!cancellationToken.IsCancellationRequested)
        {
            yield return await provider.SampleAsync(request, cancellationToken).ConfigureAwait(false);
            await Task.Delay(request.Interval, cancellationToken).ConfigureAwait(false);
        }
    }
}
