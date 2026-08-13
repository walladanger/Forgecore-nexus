using System.Globalization;
using System.Text.RegularExpressions;

namespace ForgeCore.Nexus.Benchmarks;

public enum ClpeakScenario
{
    GlobalMemoryBandwidth,
    SinglePrecisionCompute,
    DoublePrecisionCompute,
    IntegerCompute,
    Integer24BitCompute,
    TransferWrite,
    TransferRead,
    KernelLatency
}

public sealed record ClpeakProfileOptions(
    string ToolPath,
    ClpeakScenario Scenario,
    int PlatformIndex = 0,
    int DeviceIndex = 0,
    IReadOnlyList<string>? ToolPrefixArguments = null,
    IReadOnlyList<string>? AdditionalArguments = null);

public static partial class ClpeakBenchmarkProfile
{
    public static BenchmarkProfile Create(ClpeakProfileOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var arguments = options.ToolPrefixArguments?.ToList() ?? [];
        arguments.Add("-p");
        arguments.Add(options.PlatformIndex.ToString(CultureInfo.InvariantCulture));
        arguments.Add("-d");
        arguments.Add(options.DeviceIndex.ToString(CultureInfo.InvariantCulture));
        arguments.Add(ScenarioArgument(options.Scenario));
        if (options.AdditionalArguments is not null)
        {
            arguments.AddRange(options.AdditionalArguments);
        }

        return new BenchmarkProfile(
            CreateDefinition(options.Scenario),
            options.ToolPath,
            arguments,
            output => Parse(output, options.Scenario));
    }

    public static Dictionary<string, double> Parse(string output, ClpeakScenario scenario)
    {
        ArgumentNullException.ThrowIfNull(output);
        var metrics = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var regex = scenario switch
        {
            ClpeakScenario.GlobalMemoryBandwidth => FloatRegex(),
            ClpeakScenario.SinglePrecisionCompute => FloatRegex(),
            ClpeakScenario.DoublePrecisionCompute => DoubleRegex(),
            ClpeakScenario.IntegerCompute => IntRegex(),
            ClpeakScenario.Integer24BitCompute => IntRegex(),
            ClpeakScenario.TransferWrite => WriteRegex(),
            ClpeakScenario.TransferRead => ReadRegex(),
            ClpeakScenario.KernelLatency => KernelLatencyRegex(),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };

        var match = regex.Match(output);
        if (match.Success && double.TryParse(
                match.Groups["value"].Value,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var value))
        {
            metrics[MetricKey(scenario)] = value;
        }

        return metrics;
    }

    private static BenchmarkDefinition CreateDefinition(ClpeakScenario scenario)
    {
        var (displayName, key, unit, direction) = scenario switch
        {
            ClpeakScenario.GlobalMemoryBandwidth => ("clpeak Global Memory Bandwidth", "global_memory_gbps", "GB/s", BenchmarkResultDirection.HigherIsBetter),
            ClpeakScenario.SinglePrecisionCompute => ("clpeak Single Precision", "single_precision_gflops", "GFLOPS", BenchmarkResultDirection.HigherIsBetter),
            ClpeakScenario.DoublePrecisionCompute => ("clpeak Double Precision", "double_precision_gflops", "GFLOPS", BenchmarkResultDirection.HigherIsBetter),
            ClpeakScenario.IntegerCompute => ("clpeak Integer Compute", "integer_giops", "GIOPS", BenchmarkResultDirection.HigherIsBetter),
            ClpeakScenario.Integer24BitCompute => ("clpeak Integer 24-bit", "integer24_giops", "GIOPS", BenchmarkResultDirection.HigherIsBetter),
            ClpeakScenario.TransferWrite => ("clpeak Host to Device Transfer", "transfer_write_gbps", "GB/s", BenchmarkResultDirection.HigherIsBetter),
            ClpeakScenario.TransferRead => ("clpeak Device to Host Transfer", "transfer_read_gbps", "GB/s", BenchmarkResultDirection.HigherIsBetter),
            ClpeakScenario.KernelLatency => ("clpeak Kernel Launch Latency", "kernel_latency_us", "us", BenchmarkResultDirection.LowerIsBetter),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };

        return new BenchmarkDefinition(
            $"clpeak.{scenario.ToString().ToLowerInvariant()}",
            displayName,
            "Measures an OpenCL device capability represented by the verified Phoronix clpeak profile.",
            "GPU Compute",
            "1.0",
            key,
            [
                new(key, displayName, unit, direction),
                new("duration_seconds", "Trial duration", "s", BenchmarkResultDirection.LowerIsBetter)
            ]);
    }

    private static string ScenarioArgument(ClpeakScenario scenario) => scenario switch
    {
        ClpeakScenario.GlobalMemoryBandwidth => "--global-bandwidth",
        ClpeakScenario.SinglePrecisionCompute => "--compute-sp",
        ClpeakScenario.DoublePrecisionCompute => "--compute-dp",
        ClpeakScenario.IntegerCompute => "--compute-integer",
        ClpeakScenario.Integer24BitCompute => "--compute-intfast",
        ClpeakScenario.TransferWrite => "--transfer-bandwidth",
        ClpeakScenario.TransferRead => "--transfer-bandwidth",
        ClpeakScenario.KernelLatency => "--kernel-latency",
        _ => throw new ArgumentOutOfRangeException(nameof(scenario))
    };

    private static string MetricKey(ClpeakScenario scenario) => scenario switch
    {
        ClpeakScenario.GlobalMemoryBandwidth => "global_memory_gbps",
        ClpeakScenario.SinglePrecisionCompute => "single_precision_gflops",
        ClpeakScenario.DoublePrecisionCompute => "double_precision_gflops",
        ClpeakScenario.IntegerCompute => "integer_giops",
        ClpeakScenario.Integer24BitCompute => "integer24_giops",
        ClpeakScenario.TransferWrite => "transfer_write_gbps",
        ClpeakScenario.TransferRead => "transfer_read_gbps",
        ClpeakScenario.KernelLatency => "kernel_latency_us",
        _ => throw new ArgumentOutOfRangeException(nameof(scenario))
    };

    [GeneratedRegex(@"^\s*float\s*:\s*(?<value>[0-9]+(?:\.[0-9]+)?)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex FloatRegex();

    [GeneratedRegex(@"^\s*double\s*:\s*(?<value>[0-9]+(?:\.[0-9]+)?)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex DoubleRegex();

    [GeneratedRegex(@"^\s*int\s*:\s*(?<value>[0-9]+(?:\.[0-9]+)?)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex IntRegex();

    [GeneratedRegex(@"enqueueWriteBuffer\s*:\s*(?<value>[0-9]+(?:\.[0-9]+)?)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex WriteRegex();

    [GeneratedRegex(@"enqueueReadBuffer\s*:\s*(?<value>[0-9]+(?:\.[0-9]+)?)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ReadRegex();

    [GeneratedRegex(@"Kernel launch latency\s*:\s*(?<value>[0-9]+(?:\.[0-9]+)?)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex KernelLatencyRegex();
}
