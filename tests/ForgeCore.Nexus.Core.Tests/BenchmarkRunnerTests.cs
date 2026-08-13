using ForgeCore.Nexus.Benchmarks;

namespace ForgeCore.Nexus.Core.Tests;

public sealed class BenchmarkRunnerTests
{
    [Fact]
    public async Task RunAsync_StopsAfterMinimumTrialsWhenVarianceIsAcceptable()
    {
        var workload = new SequenceWorkload([100.0, 101.0, 99.0]);
        var runner = new BenchmarkRunner(TimeProvider.System);

        var result = await runner.RunAsync(workload);

        Assert.Equal(BenchmarkRunStatus.Completed, result.Status);
        Assert.Equal(4, result.Trials.Count);
        Assert.Single(result.Trials.Where(trial => trial.IsWarmup));
        Assert.Equal(3, result.Trials.Count(trial => !trial.IsWarmup));
        Assert.Equal(BenchmarkConfidence.High, result.Statistics["tokens_per_second"].Confidence);
        Assert.Equal(result.RunId, result.TelemetrySessionId);
    }

    [Fact]
    public async Task RunAsync_AddsTrialsWhenVarianceRemainsHigh()
    {
        var workload = new SequenceWorkload([100.0, 130.0, 70.0, 125.0, 75.0, 120.0, 80.0]);
        var runner = new BenchmarkRunner(TimeProvider.System);

        var result = await runner.RunAsync(workload);

        Assert.Equal(BenchmarkRunStatus.Completed, result.Status);
        Assert.Equal(7, result.Trials.Count(trial => !trial.IsWarmup));
        Assert.Equal(BenchmarkConfidence.Low, result.Statistics["tokens_per_second"].Confidence);
    }

    private sealed class SequenceWorkload(IReadOnlyList<double> measuredValues) : IBenchmarkWorkload
    {
        private int measuredIndex;

        public BenchmarkDefinition Definition { get; } = new(
            "test.sequence",
            "Sequence benchmark",
            "Test workload",
            "Tests",
            "1.0",
            "tokens_per_second",
            [
                new BenchmarkMetricDefinition(
                    "tokens_per_second",
                    "Tokens per second",
                    "tok/s",
                    BenchmarkResultDirection.HigherIsBetter)
            ],
            WarmupTrials: 1,
            MinimumMeasuredTrials: 3,
            MaximumMeasuredTrials: 7,
            RepeatVarianceThresholdPercent: 3.0);

        public Task<BenchmarkValidationResult> ValidateAsync(CancellationToken cancellationToken) =>
            Task.FromResult(BenchmarkValidationResult.Success);

        public Task<BenchmarkTrialResult> ExecuteTrialAsync(
            Guid runId,
            int trialNumber,
            bool isWarmup,
            CancellationToken cancellationToken)
        {
            var value = isWarmup
                ? 100.0
                : measuredValues[Math.Min(measuredIndex++, measuredValues.Count - 1)];

            return Task.FromResult(new BenchmarkTrialResult(
                trialNumber,
                isWarmup,
                true,
                TimeSpan.FromSeconds(1),
                new Dictionary<string, double>
                {
                    ["tokens_per_second"] = value
                }));
        }
    }
}
