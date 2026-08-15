using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using ForgeCore.Nexus.Contracts;
using ForgeCore.Nexus.Core;
using Microsoft.Win32;

namespace ForgeCore.Nexus.Platform.Windows;

[SupportedOSPlatform("windows")]
public sealed partial class WindowsSystemTelemetryProvider
    : ITelemetryProvider, IHardwareInventoryProvider, ITelemetryCatalogProvider
{
    public const string CpuUtilizationKey = "cpu.utilization";
    public const string RamUtilizationKey = "ram.utilization";
    public const string RamUsedKey = "ram.used";
    public const string RamAvailableKey = "ram.available";

    private static readonly DeviceIdentity CpuDevice = CreateDevice(
        $"windows:{Environment.MachineName}:cpu:0",
        ReadCpuName(),
        ReadCpuVendor());

    private static readonly DeviceIdentity MemoryDevice = CreateDevice(
        $"windows:{Environment.MachineName}:memory:physical",
        "System RAM",
        "System");

    public static readonly IReadOnlyDictionary<string, MetricDescriptor> Descriptors =
        new Dictionary<string, MetricDescriptor>(StringComparer.Ordinal)
        {
            [CpuUtilizationKey] = Descriptor(CpuUtilizationKey, "CPU utilization", "%", 0, 100),
            [RamUtilizationKey] = Descriptor(RamUtilizationKey, "RAM utilization", "%", 0, 100),
            [RamUsedKey] = Descriptor(RamUsedKey, "RAM used", "GiB", 0, null),
            [RamAvailableKey] = Descriptor(RamAvailableKey, "RAM available", "GiB", 0, null)
        };

    private readonly object _cpuLock = new();
    private CpuTimes? _previousCpuTimes;

    public WindowsSystemTelemetryProvider()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Windows system telemetry is only available on Windows.");
        }
    }

    public string Name => "Windows system telemetry";

    public Task<IReadOnlyList<HardwareDevice>> DiscoverAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var devices = new List<HardwareDevice>
        {
            new(
                CpuDevice,
                HardwareDeviceKind.Cpu,
                ReadCpuProperties()),
            new(
                MemoryDevice,
                HardwareDeviceKind.Memory,
                ReadMemoryProperties())
        };

        foreach (var drive in DriveInfo.GetDrives())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!drive.IsReady)
            {
                continue;
            }

            var stableId = $"windows:{Environment.MachineName}:storage:{drive.Name.ToUpperInvariant()}";
            var identity = CreateDevice(
                stableId,
                string.IsNullOrWhiteSpace(drive.VolumeLabel) ? drive.Name : $"{drive.Name} {drive.VolumeLabel}",
                "System");
            devices.Add(new HardwareDevice(
                identity,
                HardwareDeviceKind.Storage,
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["root"] = drive.RootDirectory.FullName,
                    ["format"] = drive.DriveFormat,
                    ["driveType"] = drive.DriveType.ToString(),
                    ["totalBytes"] = drive.TotalSize.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["availableBytes"] = drive.AvailableFreeSpace.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["usedBytes"] = (drive.TotalSize - drive.AvailableFreeSpace).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["usedPercent"] = (100d * (drive.TotalSize - drive.AvailableFreeSpace) / drive.TotalSize).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                }));
        }

        return Task.FromResult<IReadOnlyList<HardwareDevice>>(devices);
    }

    public Task<IReadOnlyList<MetricDescriptor>> DiscoverMetricsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<MetricDescriptor>>([.. Descriptors.Values]);
    }

    public Task<IReadOnlyList<MetricSample>> SampleAsync(
        TelemetryRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var timestamp = DateTimeOffset.UtcNow;
        var requested = request.MetricKeys is null
            ? null
            : new HashSet<string>(request.MetricKeys, StringComparer.Ordinal);
        var samples = new List<MetricSample>(4);

        Add(CpuUtilizationKey, CpuDevice.Id, ReadCpuUtilization());

        var memory = ReadMemoryStatus();
        var totalGiB = ToGiB(memory.TotalPhysical);
        var availableGiB = ToGiB(memory.AvailablePhysical);
        var usedGiB = totalGiB - availableGiB;
        var usedPercent = memory.TotalPhysical == 0
            ? 0
            : 100d * (memory.TotalPhysical - memory.AvailablePhysical) / memory.TotalPhysical;
        Add(RamUtilizationKey, MemoryDevice.Id, usedPercent);
        Add(RamUsedKey, MemoryDevice.Id, usedGiB);
        Add(RamAvailableKey, MemoryDevice.Id, availableGiB);

        return Task.FromResult<IReadOnlyList<MetricSample>>(samples);

        void Add(string key, Guid deviceId, double value)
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
                MetricSourceKind.Actual,
                MetricConfidence.High,
                Name));
        }
    }

    private double ReadCpuUtilization()
    {
        if (GetSystemTimes(out var idle, out var kernel, out var user) == 0)
        {
            throw new InvalidOperationException("Windows did not return system CPU times.");
        }

        var current = new CpuTimes(ToUInt64(idle), ToUInt64(kernel), ToUInt64(user));
        lock (_cpuLock)
        {
            var previous = _previousCpuTimes;
            _previousCpuTimes = current;
            if (previous is null)
            {
                return 0;
            }

            var idleDelta = current.Idle - previous.Value.Idle;
            var totalDelta =
                (current.Kernel - previous.Value.Kernel) +
                (current.User - previous.Value.User);
            return totalDelta == 0
                ? 0
                : Math.Clamp(100d * (totalDelta - idleDelta) / totalDelta, 0, 100);
        }
    }

    private static MemoryStatus ReadMemoryStatus()
    {
        var status = new MemoryStatus
        {
            Length = (uint)Marshal.SizeOf<MemoryStatus>()
        };
        if (GlobalMemoryStatusEx(ref status) == 0)
        {
            throw new InvalidOperationException("Windows did not return physical memory status.");
        }

        return status;
    }

    private static string ReadCpuName()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
        return key?.GetValue("ProcessorNameString") as string ?? "Windows CPU";
    }

    private static string ReadCpuVendor()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
        return key?.GetValue("VendorIdentifier") as string ?? "Unknown";
    }

    private static Dictionary<string, string> ReadCpuProperties()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
        var properties = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["architecture"] = RuntimeInformation.ProcessArchitecture.ToString(),
            ["logicalProcessors"] = Environment.ProcessorCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["identifier"] = key?.GetValue("Identifier")?.ToString() ?? "Unavailable",
            ["processorName"] = key?.GetValue("ProcessorNameString")?.ToString()?.Trim() ?? "Unavailable",
            ["vendor"] = key?.GetValue("VendorIdentifier")?.ToString() ?? "Unavailable"
        };
        if (key?.GetValue("~MHz") is int clockMhz)
        {
            properties["reportedClockMHz"] = clockMhz.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        return properties;
    }

    private static Dictionary<string, string> ReadMemoryProperties()
    {
        var memory = ReadMemoryStatus();
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["totalBytes"] = memory.TotalPhysical.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["availableBytes"] = memory.AvailablePhysical.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["usedBytes"] = (memory.TotalPhysical - memory.AvailablePhysical).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["memoryLoadPercent"] = memory.MemoryLoad.ToString(System.Globalization.CultureInfo.InvariantCulture)
        };
    }

    private static DeviceIdentity CreateDevice(string stableId, string displayName, string vendor) =>
        new(StableIdentity.Create(stableId), stableId, displayName.Trim(), vendor);

    private static MetricDescriptor Descriptor(
        string key,
        string displayName,
        string unit,
        double? minimum,
        double? maximum) =>
        new(MetricIdentity.ForKey(key), key, displayName, unit, minimum, maximum);

    private static double ToGiB(ulong bytes) => bytes / 1_073_741_824d;

    private static ulong ToUInt64(FileTime time) =>
        ((ulong)time.HighDateTime << 32) | time.LowDateTime;

    [LibraryImport("kernel32.dll")]
    private static partial int GetSystemTimes(
        out FileTime idleTime,
        out FileTime kernelTime,
        out FileTime userTime);

    [LibraryImport("kernel32.dll")]
    private static partial int GlobalMemoryStatusEx(ref MemoryStatus buffer);

    private readonly record struct CpuTimes(ulong Idle, ulong Kernel, ulong User);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint LowDateTime;
        public uint HighDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }
}
