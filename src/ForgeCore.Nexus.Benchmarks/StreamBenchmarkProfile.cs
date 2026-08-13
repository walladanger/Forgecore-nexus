using System.Globalization;
using System.Text.RegularExpressions;

namespace ForgeCore.Nexus.Benchmarks;

public enum StreamScenario
{
    Copy,
    Scale,
    Add,
    Triad
}

public sealed record StreamProfileOptions(
    string ToolPath,
    StreamScenario Scenario,
    IReadOnlyList<string>? ToolArguments = null);

public static partial class StreamBenchmarkProfile
{
    public static BenchmarkProfile Create(StreamProfileOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var key = $"{options.Scenario.ToString().ToLowerInvariant()}_mbps";
        var definition = new BenchmarkDefinition(
            $"stream.{options.Scenario.ToString().ToLowerInvariant()}",
            $"STREAM {options.Scenario}",
            "Measures system RAM bandwidth using the Copy, Scale, Add, and Triad result families in the Phoronix STREAM profile.",
            "System Memory",
            "1.0",
            key,
            [
                new("copy_mbps", "Copy bandwidth", "MB/s", BenchmarkResultDirection.HigherIsBetter),
                new("scale_mbps", "Scale bandwidth", "MB/s", BenchmarkResultDirection.HigherIsBetter),
                new("add_mbps", "Add bandwidth", "MB/s", BenchmarkResultDirection.HigherIsBetter),
                new("triad_mbps", "Triad bandwidth", "MB/s", BenchmarkResultDirection.HigherIsBetter),
                new("duration_seconds", "Trial duration", "s", BenchmarkResultDirection.LowerIsBetter)
            ],
            WarmupTrials: 1,
            MinimumMeasuredTrials: 5,
            MaximumMeasuredTrials: 9,
            RepeatVarianceThresholdPercent: 3.0);

        return new BenchmarkProfile(
            definition,
            options.ToolPath,
            options.ToolArguments ?? Array.Empty<string>(),
            Parse);
    }

    public static Dictionary<string, double> Parse(string output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var metrics = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in StreamLineRegex().Matches(output))
        {
            if (double.TryParse(
                    match.Groups["value"].Value,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out var value))
            {
                metrics[$"{match.Groups["kind"].Value.ToLowerInvariant()}_mbps"] = value;
            }
        }

        return metrics;
    }

    [GeneratedRegex(@"^\s*(?<kind>Copy|Scale|Add|Triad):\s+(?<value>[0-9]+(?:\.[0-9]+)?)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex StreamLineRegex();
}
