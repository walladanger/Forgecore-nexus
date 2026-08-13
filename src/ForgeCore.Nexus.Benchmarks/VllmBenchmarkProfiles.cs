using System.Globalization;

namespace ForgeCore.Nexus.Benchmarks;

public enum VllmBenchmarkMode
{
    Throughput,
    Latency
}

public sealed record VllmProfileOptions(
    string ToolPath,
    string Model,
    VllmBenchmarkMode Mode,
    int TensorParallelSize = 1,
    string? DatasetName = null,
    string? DatasetPath = null,
    int? NumPrompts = null,
    IReadOnlyList<string>? ToolPrefixArguments = null,
    IReadOnlyList<string>? AdditionalArguments = null);

public static class VllmBenchmarkProfiles
{
    public static BenchmarkProfile Create(VllmProfileOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var arguments = options.ToolPrefixArguments?.ToList() ?? [];
        arguments.Add("bench");
        arguments.Add(options.Mode == VllmBenchmarkMode.Throughput ? "throughput" : "latency");
        arguments.Add("--model");
        arguments.Add(options.Model);
        arguments.Add("--tensor-parallel-size");
        arguments.Add(options.TensorParallelSize.ToString(CultureInfo.InvariantCulture));

        AddOptional(arguments, "--dataset-name", options.DatasetName);
        AddOptional(arguments, "--dataset-path", options.DatasetPath);
        if (options.NumPrompts is int numPrompts)
        {
            arguments.Add("--num-prompts");
            arguments.Add(numPrompts.ToString(CultureInfo.InvariantCulture));
        }

        if (options.AdditionalArguments is not null)
        {
            arguments.AddRange(options.AdditionalArguments);
        }

        return new BenchmarkProfile(
            CreateDefinition(options.Mode),
            options.ToolPath,
            arguments,
            VllmBenchmarkParser.Parse);
    }

    private static BenchmarkDefinition CreateDefinition(VllmBenchmarkMode mode)
    {
        var metrics = new List<BenchmarkMetricDefinition>
        {
            new("requests_per_second", "Requests per second", "req/s", BenchmarkResultDirection.HigherIsBetter),
            new("total_tokens_per_second", "Total tokens per second", "tok/s", BenchmarkResultDirection.HigherIsBetter),
            new("output_tokens_per_second", "Output tokens per second", "tok/s", BenchmarkResultDirection.HigherIsBetter),
            new("average_latency_seconds", "Average latency", "s", BenchmarkResultDirection.LowerIsBetter),
            new("p10_latency_seconds", "P10 latency", "s", BenchmarkResultDirection.LowerIsBetter),
            new("p25_latency_seconds", "P25 latency", "s", BenchmarkResultDirection.LowerIsBetter),
            new("p50_latency_seconds", "P50 latency", "s", BenchmarkResultDirection.LowerIsBetter),
            new("p75_latency_seconds", "P75 latency", "s", BenchmarkResultDirection.LowerIsBetter),
            new("p90_latency_seconds", "P90 latency", "s", BenchmarkResultDirection.LowerIsBetter),
            new("p99_latency_seconds", "P99 latency", "s", BenchmarkResultDirection.LowerIsBetter),
            new("duration_seconds", "Trial duration", "s", BenchmarkResultDirection.LowerIsBetter)
        };

        return new BenchmarkDefinition(
            $"vllm.{mode.ToString().ToLowerInvariant()}",
            mode == VllmBenchmarkMode.Throughput ? "vLLM Throughput" : "vLLM Latency",
            "Measures vLLM throughput and latency using the same result families captured by the Phoronix vLLM profile.",
            "LLM Inference",
            "1.0",
            mode == VllmBenchmarkMode.Throughput ? "output_tokens_per_second" : "average_latency_seconds",
            metrics);
    }

    private static void AddOptional(List<string> arguments, string name, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        arguments.Add(name);
        arguments.Add(value);
    }
}
