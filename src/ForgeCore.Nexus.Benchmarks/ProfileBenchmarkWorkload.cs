namespace ForgeCore.Nexus.Benchmarks;

public sealed class ProfileBenchmarkWorkload(
    BenchmarkProfile profile,
    ProcessBenchmarkExecutor processExecutor) : IBenchmarkWorkload
{
    public BenchmarkDefinition Definition { get; } = profile.Definition;

    public Task<BenchmarkValidationResult> ValidateAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(string.IsNullOrWhiteSpace(profile.ToolPath)
            ? BenchmarkValidationResult.Failure("A benchmark tool is required.")
            : BenchmarkValidationResult.Success);
    }

    public async Task<BenchmarkTrialResult> ExecuteTrialAsync(
        Guid runId,
        int trialNumber,
        bool isWarmup,
        CancellationToken cancellationToken)
    {
        _ = runId;
        var result = await processExecutor.RunAsync(
            profile.ToolPath,
            profile.ToolArguments,
            profile.ToolDirectory,
            cancellationToken).ConfigureAwait(false);

        if (result.ExitCode != 0)
        {
            return new BenchmarkTrialResult(
                trialNumber,
                isWarmup,
                false,
                result.Duration,
                new Dictionary<string, double>(),
                result.ExitCode,
                result.StandardOutput,
                result.StandardError,
                $"Benchmark tool returned code {result.ExitCode}.");
        }

        var metrics = new Dictionary<string, double>(profile.ParseResults(result.StandardOutput), StringComparer.OrdinalIgnoreCase)
        {
            ["duration_seconds"] = result.Duration.TotalSeconds
        };
        var succeeded = metrics.ContainsKey(Definition.PrimaryMetricKey);

        return new BenchmarkTrialResult(
            trialNumber,
            isWarmup,
            succeeded,
            result.Duration,
            metrics,
            result.ExitCode,
            result.StandardOutput,
            result.StandardError,
            succeeded ? null : "ForgeCore could not parse the primary benchmark metric.");
    }
}
