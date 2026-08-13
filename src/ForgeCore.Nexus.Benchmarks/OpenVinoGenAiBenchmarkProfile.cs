using System.Globalization;
using System.Text.RegularExpressions;

namespace ForgeCore.Nexus.Benchmarks;

public sealed record OpenVinoGenAiProfileOptions(
    string ToolPath,
    string BenchmarkScript,
    string Model,
    string Device = "CPU",
    int Iterations = 10,
    IReadOnlyList<string>? ToolPrefixArguments = null,
    IReadOnlyList<string>? AdditionalArguments = null);

public static partial class OpenVinoGenAiBenchmarkProfile
{
    public static BenchmarkProfile Create(OpenVinoGenAiProfileOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var arguments = options.ToolPrefixArguments?.ToList() ?? [];
        arguments.Add(options.BenchmarkScript);
        arguments.Add("-n");
        arguments.Add(options.Iterations.ToString(CultureInfo.InvariantCulture));
        arguments.Add("-m");
        arguments.Add(options.Model);
        arguments.Add("-d");
        arguments.Add(options.Device);
        if (options.AdditionalArguments is not null)
        {
            arguments.AddRange(options.AdditionalArguments);
        }

        return new BenchmarkProfile(CreateDefinition(), options.ToolPath, arguments, Parse);
    }

    public static Dictionary<string, double> Parse(string output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var metrics = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var match = AverageRegex().Match(output);
        if (!match.Success)
        {
            return metrics;
        }

        Add(metrics, "time_to_first_token_ms", match.Groups["first"].Value);
        Add(metrics, "second_token_latency_ms", match.Groups["second"].Value);
        Add(metrics, "tokens_per_second", match.Groups["throughput"].Value);
        return metrics;
    }

    private static BenchmarkDefinition CreateDefinition() => new(
        "openvino-genai.llm",
        "OpenVINO GenAI LLM",
        "Measures GenAI token throughput and first-token latency following the Phoronix OpenVINO GenAI result format.",
        "LLM Inference",
        "1.0",
        "tokens_per_second",
        [
            new("tokens_per_second", "Second-token throughput", "tok/s", BenchmarkResultDirection.HigherIsBetter),
            new("time_to_first_token_ms", "Time to first token", "ms", BenchmarkResultDirection.LowerIsBetter),
            new("second_token_latency_ms", "Second-token latency", "ms", BenchmarkResultDirection.LowerIsBetter),
            new("duration_seconds", "Trial duration", "s", BenchmarkResultDirection.LowerIsBetter)
        ]);

    private static void Add(Dictionary<string, double> metrics, string key, string value)
    {
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
            metrics[key] = parsed;
        }
    }

    [GeneratedRegex(@"\[Average\].*?1st token latency:\s*(?<first>[0-9]+(?:\.[0-9]+)?)\s*ms/token,\s*2nd token latency:\s*(?<second>[0-9]+(?:\.[0-9]+)?)\s*ms/token,\s*2nd tokens throughput:\s*(?<throughput>[0-9]+(?:\.[0-9]+)?)\s*tokens/s", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex AverageRegex();
}
