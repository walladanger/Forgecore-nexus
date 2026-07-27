using System.Diagnostics;
using System.Globalization;
using ForgeCore.Nexus.Contracts;
using ForgeCore.Nexus.Core;

namespace ForgeCore.Nexus.Gpu.Nvidia;

/// <summary>Read-only NVIDIA discovery and telemetry through the driver-supplied nvidia-smi tool.</summary>
public sealed class NvidiaSmiTelemetryProvider
    : ITelemetryProvider, IHardwareInventoryProvider, ITelemetryCatalogProvider
{
    public const string UtilizationKey = "gpu.utilization";
    public const string VramUsedKey = "gpu.vram.used";
    public const string VramTotalKey = "gpu.vram.total";
    public const string VramUtilizationKey = "gpu.vram.utilization";
    public const string TemperatureKey = "gpu.temperature";
    public const string GraphicsClockKey = "gpu.clock.graphics";
    public const string MemoryClockKey = "gpu.clock.memory";
    public const string PowerKey = "gpu.power";
    public const string PcieGenerationKey = "gpu.pcie.generation";
    public const string PcieWidthKey = "gpu.pcie.width";

    private const string InventoryQuery = "index,uuid,name,memory.total,driver_version,pci.bus_id";
    private const string TelemetryQuery =
        "index,uuid,utilization.gpu,memory.used,memory.total,temperature.gpu," +
        "clocks.current.graphics,clocks.current.memory,power.draw," +
        "pcie.link.gen.current,pcie.link.width.current";

    public static readonly IReadOnlyDictionary<string, MetricDescriptor> Descriptors =
        new Dictionary<string, MetricDescriptor>(StringComparer.Ordinal)
        {
            [UtilizationKey] = Descriptor(UtilizationKey, "GPU utilization", "%", 0, 100),
            [VramUsedKey] = Descriptor(VramUsedKey, "VRAM used", "MiB", 0, null),
            [VramTotalKey] = Descriptor(VramTotalKey, "VRAM total", "MiB", 0, null),
            [VramUtilizationKey] = Descriptor(VramUtilizationKey, "VRAM utilization", "%", 0, 100),
            [TemperatureKey] = Descriptor(TemperatureKey, "GPU temperature", "°C", 0, null),
            [GraphicsClockKey] = Descriptor(GraphicsClockKey, "GPU graphics clock", "MHz", 0, null),
            [MemoryClockKey] = Descriptor(MemoryClockKey, "GPU memory clock", "MHz", 0, null),
            [PowerKey] = Descriptor(PowerKey, "GPU board power", "W", 0, null),
            [PcieGenerationKey] = Descriptor(PcieGenerationKey, "PCIe generation", "generation", 1, null),
            [PcieWidthKey] = Descriptor(PcieWidthKey, "PCIe link width", "lanes", 1, null)
        };

    private readonly string _executablePath;

    public NvidiaSmiTelemetryProvider(string? executablePath = null) =>
        _executablePath = executablePath ?? ResolveExecutable();

    public string Name => "NVIDIA nvidia-smi";

    public async Task<IReadOnlyList<HardwareDevice>> DiscoverAsync(CancellationToken cancellationToken)
    {
        var output = await QueryAsync(InventoryQuery, cancellationToken).ConfigureAwait(false);
        var devices = new List<HardwareDevice>();
        foreach (var columns in ParseRows(output, expectedColumns: 6))
        {
            var stableId = $"nvidia:{columns[1]}";
            var identity = new DeviceIdentity(
                StableIdentity.Create(stableId),
                stableId,
                columns[2],
                "NVIDIA");
            devices.Add(new HardwareDevice(
                identity,
                HardwareDeviceKind.Gpu,
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["index"] = columns[0],
                    ["uuid"] = columns[1],
                    ["totalVramMiB"] = columns[3],
                    ["driverVersion"] = columns[4],
                    ["pciBusId"] = columns[5]
                }));
        }

        return devices;
    }

    public Task<IReadOnlyList<MetricDescriptor>> DiscoverMetricsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<MetricDescriptor>>([.. Descriptors.Values]);
    }

    public async Task<IReadOnlyList<MetricSample>> SampleAsync(
        TelemetryRequest request,
        CancellationToken cancellationToken)
    {
        var output = await QueryAsync(TelemetryQuery, cancellationToken).ConfigureAwait(false);
        var requested = request.MetricKeys is null
            ? null
            : new HashSet<string>(request.MetricKeys, StringComparer.Ordinal);
        var timestamp = DateTimeOffset.UtcNow;
        var samples = new List<MetricSample>();

        foreach (var columns in ParseRows(output, expectedColumns: 11))
        {
            var deviceId = StableIdentity.Create($"nvidia:{columns[1]}");
            Add(UtilizationKey, columns[2]);
            Add(VramUsedKey, columns[3]);
            Add(VramTotalKey, columns[4]);
            Add(TemperatureKey, columns[5]);
            Add(GraphicsClockKey, columns[6]);
            Add(MemoryClockKey, columns[7]);
            Add(PowerKey, columns[8]);
            Add(PcieGenerationKey, columns[9], MetricConfidence.Medium);
            Add(PcieWidthKey, columns[10], MetricConfidence.Medium);

            if (TryParseNumber(columns[3], out var used) &&
                TryParseNumber(columns[4], out var total) &&
                total > 0)
            {
                AddValue(VramUtilizationKey, 100d * used / total, MetricConfidence.High);
            }

            void Add(string key, string rawValue, MetricConfidence confidence = MetricConfidence.High)
            {
                if (TryParseNumber(rawValue, out var value))
                {
                    AddValue(key, value, confidence);
                }
            }

            void AddValue(string key, double value, MetricConfidence confidence)
            {
                if (requested is not null && !requested.Contains(key))
                {
                    return;
                }

                samples.Add(new MetricSample(
                    Guid.NewGuid(),
                    Descriptors[key].Id,
                    deviceId,
                    value,
                    timestamp,
                    MetricSourceKind.Reported,
                    confidence,
                    Name));
            }
        }

        return samples;
    }

    private async Task<string> QueryAsync(string fields, CancellationToken cancellationToken)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = _executablePath,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.StartInfo.ArgumentList.Add($"--query-gpu={fields}");
        process.StartInfo.ArgumentList.Add("--format=csv,noheader,nounits");

        try
        {
            if (!process.Start())
            {
                throw new InvalidOperationException("nvidia-smi could not be started.");
            }

            var standardOutput = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var standardError = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            var output = await standardOutput.ConfigureAwait(false);
            var error = await standardError.ConfigureAwait(false);
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(error)
                        ? $"nvidia-smi exited with code {process.ExitCode}."
                        : error.Trim());
            }

            return output;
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

    private static IEnumerable<string[]> ParseRows(string output, int expectedColumns)
    {
        foreach (var line in output.Split(
                     ['\r', '\n'],
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var columns = line.Split(',', StringSplitOptions.TrimEntries);
            if (columns.Length == expectedColumns)
            {
                yield return columns;
            }
        }
    }

    private static bool TryParseNumber(string value, out double number) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number);

    private static MetricDescriptor Descriptor(
        string key,
        string displayName,
        string unit,
        double? minimum,
        double? maximum) =>
        new(MetricIdentity.ForKey(key), key, displayName, unit, minimum, maximum);

    private static string ResolveExecutable()
    {
        if (!OperatingSystem.IsWindows())
        {
            return "nvidia-smi";
        }

        string?[] roots =
        [
            Environment.GetEnvironmentVariable("ProgramW6432"),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetEnvironmentVariable("SystemRoot")
        ];
        string[] relativePaths =
        [
            Path.Combine("NVIDIA Corporation", "NVSMI", "nvidia-smi.exe"),
            Path.Combine("System32", "nvidia-smi.exe")
        ];
        foreach (var root in roots.Where(root => !string.IsNullOrWhiteSpace(root)))
        {
            foreach (var relativePath in relativePaths)
            {
                var candidate = Path.Combine(root!, relativePath);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return "nvidia-smi.exe";
    }
}
