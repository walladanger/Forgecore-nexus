using System.Globalization;
using System.Text.RegularExpressions;

namespace ForgeCore.Nexus.Benchmarks;

public enum LlamaBenchScenario
{
    TextGeneration128,
    PromptProcessing512,
    PromptProcessing1024,
    PromptProcessing2048
}

public sealed record LlamaBenchOptions(
    string ExecutablePath,
    string ModelPath,
    LlamaBenchScenario Scenario,
    int Threads,
    int GpuLayers = 999,
    int InternalRepetitions = 5,
    IReadOnlyList<string>? AdditionalArguments = null);

public sealed partial class LlamaBenchWorkload(
    LlamaBenchOptions options,
    ProcessBenchmarkExecutor processExecutor) : IBenchmarkWorkload
{
    public BenchmarkDefinition Definition { get; } = CreateDefinition(options.Scenario);

    public Task<BenchmarkValidationResult> ValidateAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var errors = new List<string>();

        if (!File.Exists(options.ExecutablePath))
        {
            errors.Add($"llama-bench executable not found: {options.ExecutablePath}");
        }

        if (!File.Exists(options.ModelPath))
        {
            errors.Add($"GGUF model not found: {options.ModelPath}");
        }

        if (options.Threads < 1)
        {
            errors.Add("Thread count must be at least one.");
        }

        if (options.InternalRepetitions < 1)
        {
            errors.Add("Internal repetitions must be at least one.");
        }

        return Task.FromResult(errors.Count == 0
            ? BenchmarkValidationResult.Success
            : BenchmarkValidationResult.Failure(errors.ToArray()));
    }

    public async Task<BenchmarkTrialResult> ExecuteTrialAsync(
        Guid runId,
        int trialNumber,
        bool isWarmup,
        CancellationToken cancellationToken)
    {
        var arguments = BuildArguments(options);
        var workingDirectory = Path.GetDirectoryName(options.ExecutablePath);
        var execution = await processExecutor.RunAsync(
            options.ExecutablePath,
            arguments,
            workingDirectory,
            cancellationToken).ConfigureAwait(false);

        if (execution.ExitCode != 0)
        {
            return new BenchmarkTrialResult(
                trialNumber,
                isWarmup,
                false,
                execution.Duration,
                new Dictionary<string, double>(),
                execution.ExitCode,
                execution.StandardOutput,
                execution.StandardError,
                $"llama-bench exited with code {execution.ExitCode}.");
        }

        if (!TryParseTokensPerSecond(execution.StandardOutput, out var tokensPerSecond))
        {
            return new BenchmarkTrialResult(
                trialNumber,
                isWarmup,
                false,
                execution.Duration,
                new Dictionary<string, double>(),
                execution.ExitCode,
                execution.StandardOutput,
                execution.StandardError,
                "ForgeCore could not parse tokens/second from llama-bench output.");
        }

        return new BenchmarkTrialResult(
            trialNumber,
            isWarmup,
            true,
            execution.Duration,
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
            {
                ["tokens_per_second"] = tokensPerSecond,
                ["duration_seconds"] = execution.Duration.TotalSeconds
            },
            execution.ExitCode,
            execution.StandardOutput,
            execution.StandardError);
    }

    public static bool TryParseTokensPerSecond(string output, out double value)
    {
        ArgumentNullException.ThrowIfNull(output);

        foreach (var line in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Reverse())
        {
            var match = LlamaBenchResultRegex().Match(line);
            if (match.Success && double.TryParse(
                    match.Groups["value"].Value,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out value))
            {
                return true;
            }
        }

        value = 0d;
        return false;
    }

    private static IReadOnlyList<string> BuildArguments(LlamaBenchOptions options)
    {
        var arguments = new List<string>
        {
            "-m", options.ModelPath,
            "-t", options.Threads.ToString(CultureInfo.InvariantCulture),
            "-ngl", options.GpuLayers.ToString(CultureInfo.InvariantCulture),
            "-r", options.InternalRepetitions.ToString(CultureInfo.InvariantCulture)
        };

        switch (options.Scenario)
        {
            case LlamaBenchScenario.TextGeneration128:
                arguments.AddRange(["-n", "128", "-p", "0"]);
                break;
            case LlamaBenchScenario.PromptProcessing512:
                arguments.AddRange(["-n", "0", "-p", "512"]);
                break;
            case LlamaBenchScenario.PromptProcessing1024:
                arguments.AddRange(["-n", "0", "-p", "1024"]);
                break;
            case LlamaBenchScenario.PromptProcessing2048:
                arguments.AddRange(["-n", "0", "-p", "2048"]);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(options.Scenario));
        }

        if (options.AdditionalArguments is not null)
        {
            arguments.AddRange(options.AdditionalArguments);
        }

        return arguments;
    }

    private static BenchmarkDefinition CreateDefinition(LlamaBenchScenario scenario)
    {
        var displayName = scenario switch
        {
            LlamaBenchScenario.TextGeneration128 => "llama.cpp Text Generation 128",
            LlamaBenchScenario.PromptProcessing512 => "llama.cpp Prompt Processing 512",
            LlamaBenchScenario.PromptProcessing1024 => "llama.cpp Prompt Processing 1024",
            LlamaBenchScenario.PromptProcessing2048 => "llama.cpp Prompt Processing 2048",
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };

        return new BenchmarkDefinition(
            $"llama-bench.{scenario.ToString().ToLowerInvariant()}",
            displayName,
            "Measures llama.cpp inference throughput using the same core scenarios used by the Phoronix llama.cpp profile, with ForgeCore-managed repetition and variance analysis.",
            "LLM Inference",
            "1.0",
            "tokens_per_second",
            [
                new BenchmarkMetricDefinition(
                    "tokens_per_second",
                    "Tokens per second",
                    "tok/s",
                    BenchmarkResultDirection.HigherIsBetter),
                new BenchmarkMetricDefinition(
                    "duration_seconds",
                    "Trial duration",
                    "s",
                    BenchmarkResultDirection.LowerIsBetter)
            ]);
    }

    [GeneratedRegex(@"\|\s*(?<value>[0-9]+(?:\.[0-9]+)?)\s*±\s*[0-9]+(?:\.[0-9]+)?\s*\|", RegexOptions.CultureInvariant)]
    private static partial Regex LlamaBenchResultRegex();
}
