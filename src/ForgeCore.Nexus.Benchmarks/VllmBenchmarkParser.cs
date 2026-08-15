using System.Globalization;
using System.Text.RegularExpressions;

namespace ForgeCore.Nexus.Benchmarks;

public static partial class VllmBenchmarkParser
{
    public static Dictionary<string, double> Parse(string output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var metrics = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        ParseThroughput(output, metrics);
        ParseLatency(output, metrics);
        return metrics;
    }

    private static void ParseThroughput(string output, Dictionary<string, double> metrics)
    {
        var match = ThroughputRegex().Match(output);
        if (!match.Success)
        {
            return;
        }

        Add(metrics, "requests_per_second", match.Groups["requests"].Value);
        Add(metrics, "total_tokens_per_second", match.Groups["total"].Value);
        Add(metrics, "output_tokens_per_second", match.Groups["output"].Value);
    }

    private static void ParseLatency(string output, Dictionary<string, double> metrics)
    {
        var average = AverageLatencyRegex().Match(output);
        if (average.Success)
        {
            Add(metrics, "average_latency_seconds", average.Groups["value"].Value);
        }

        foreach (Match match in PercentileLatencyRegex().Matches(output))
        {
            Add(metrics, $"p{match.Groups["percentile"].Value}_latency_seconds", match.Groups["value"].Value);
        }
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

    [GeneratedRegex(@"Avg latency:\s*(?<value>[0-9]+(?:\.[0-9]+)?)\s+seconds", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex AverageLatencyRegex();

    [GeneratedRegex(@"(?<percentile>10|25|50|75|90|99)% percentile latency:\s*(?<value>[0-9]+(?:\.[0-9]+)?)\s+seconds", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex PercentileLatencyRegex();
}
