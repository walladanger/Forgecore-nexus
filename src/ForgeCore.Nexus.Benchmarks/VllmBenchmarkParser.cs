using System.Globalization;
using System.Text.RegularExpressions;

namespace ForgeCore.Nexus.Benchmarks;

public static partial class VllmBenchmarkParser
{
    public static Dictionary<string, double> Parse(string output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var metrics = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var match = ThroughputRegex().Match(output);
        if (match.Success)
        {
            Add(metrics, "requests_per_second", match.Groups["requests"].Value);
            Add(metrics, "total_tokens_per_second", match.Groups["total"].Value);
            Add(metrics, "output_tokens_per_second", match.Groups["output"].Value);
        }

        return metrics;
    }

    private static void Add(Dictionary<string, double> metrics, string key, string value)
    {
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
            metrics[key] = parsed;
        }
    }

    [GeneratedRegex(@"Throughput:\s*(?<requests>[0-9]+(?:\.[0-9]+)?)\s+requests/s,\s*(?<total>[0-9]+(?:\.[0-9]+)?)\s+total tokens/s,\s*(?<output>[0-9]+(?:\.[0-9]+)?)\s+output tokens/s", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ThroughputRegex();
}
