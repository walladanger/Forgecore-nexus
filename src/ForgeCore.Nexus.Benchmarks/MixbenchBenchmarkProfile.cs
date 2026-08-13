using System.Globalization;
using System.Text.RegularExpressions;

namespace ForgeCore.Nexus.Benchmarks;

public enum MixbenchBackend
{
    OpenCl,
    Cuda,
    Hip
}

public sealed record MixbenchProfileOptions(
    string ToolPath,
    MixbenchBackend Backend,
    IReadOnlyList<string>? ToolArguments = null);

public static partial class MixbenchBenchmarkProfile
{
    public static BenchmarkProfile Create(MixbenchProfileOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var definition = new BenchmarkDefinition(
            $"mixbench.{options.Backend.ToString().ToLowerInvariant()}",
            $"Mixbench {options.Backend}",
            "Measures mixed GPU operational intensity using the 256-iteration result row used by the Phoronix Mixbench profile.",
            "GPU Compute",
            "1.0",
            "single_precision_gflops",
            Metrics(options.Backend));

        return new BenchmarkProfile(
            definition,
            options.ToolPath,
            options.ToolArguments ?? Array.Empty<string>(),
            output => Parse(output, options.Backend));
    }

    public static Dictionary<string, double> Parse(string output, MixbenchBackend backend)
    {
        ArgumentNullException.ThrowIfNull(output);
        var metrics = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var line = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(candidate => Row256Regex().IsMatch(candidate));
        if (line is null)
        {
            return metrics;
        }

        var values = NumberRegex().Matches(line)
            .Select(match => double.Parse(match.Value, NumberStyles.Float, CultureInfo.InvariantCulture))
            .ToArray();

        if (backend == MixbenchBackend.OpenCl)
        {
            AddByIndex(metrics, values, "single_precision_gflops", 3);
            AddByIndex(metrics, values, "double_precision_gflops", 7);
            AddByIndex(metrics, values, "half_precision_gflops", 11);
            AddByIndex(metrics, values, "integer_giops", 15);
        }
        else
        {
            AddByIndex(metrics, values, "single_precision_gflops", 3);
            AddByIndex(metrics, values, "packed_single_precision_gflops", 7);
            AddByIndex(metrics, values, "double_precision_gflops", 11);
            AddByIndex(metrics, values, "half_precision_gflops", 15);
            AddByIndex(metrics, values, "integer_giops", 19);
        }

        return metrics;
    }

    private static List<BenchmarkMetricDefinition> Metrics(MixbenchBackend backend)
    {
        var metrics = new List<BenchmarkMetricDefinition>
        {
            new("single_precision_gflops", "Single precision", "GFLOPS", BenchmarkResultDirection.HigherIsBetter),
            new("double_precision_gflops", "Double precision", "GFLOPS", BenchmarkResultDirection.HigherIsBetter),
            new("half_precision_gflops", "Half precision", "GFLOPS", BenchmarkResultDirection.HigherIsBetter),
            new("integer_giops", "Integer compute", "GIOPS", BenchmarkResultDirection.HigherIsBetter),
            new("duration_seconds", "Trial duration", "s", BenchmarkResultDirection.LowerIsBetter)
        };

        if (backend is MixbenchBackend.Cuda or MixbenchBackend.Hip)
        {
            metrics.Insert(1, new BenchmarkMetricDefinition(
                "packed_single_precision_gflops",
                "Packed single precision",
                "GFLOPS",
                BenchmarkResultDirection.HigherIsBetter));
        }

        return metrics;
    }

    private static void AddByIndex(Dictionary<string, double> metrics, IReadOnlyList<double> values, string key, int index)
    {
        if (index < values.Count)
        {
            metrics[key] = values[index];
        }
    }

    [GeneratedRegex(@"^\s*256\s*,", RegexOptions.CultureInvariant)]
    private static partial Regex Row256Regex();

    [GeneratedRegex(@"[-+]?[0-9]+(?:\.[0-9]+)?", RegexOptions.CultureInvariant)]
    private static partial Regex NumberRegex();
}
