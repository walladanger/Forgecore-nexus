using ForgeCore.Nexus.Benchmarks;
using Microsoft.Extensions.Logging;

namespace ForgeCore.Nexus.Core.Tests;

public sealed class BenchmarkLoggingTests
{
    [Fact]
    public async Task RunAsync_LogsBenchmarkLifecycleAndRepeatability()
    {
        var logger = new RecordingLogger<BenchmarkRunner>();
        var runner = new BenchmarkRunner(TimeProvider.System, logger);

        var result = await runner.RunAsync(new StableBenchmarkWorkload());

        Assert.Equal(BenchmarkRunStatus.Completed, result.Status);
        Assert.Contains(logger.Messages, message => message.Contains("started for test.logging", StringComparison.Ordinal));
        Assert.Contains(logger.Messages, message => message.Contains("starting warm-up trial 1", StringComparison.Ordinal));
        Assert.Contains(logger.Messages, message => message.Contains("starting measured trial 1", StringComparison.Ordinal));
        Assert.Contains(logger.Messages, message => message.Contains("repeatability check", StringComparison.Ordinal));
        Assert.Contains(logger.Messages, message => message.Contains("completed for test.logging", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RunAsync_LogsProcessExecutionAndRedactsSensitiveArguments()
    {
        var logger = new RecordingLogger<ProcessBenchmarkExecutor>();
        var executor = new ProcessBenchmarkExecutor(logger);
        var toolPath = OperatingSystem.IsWindows()
            ? Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe"
            : "/bin/sh";
        IReadOnlyList<string> arguments = OperatingSystem.IsWindows()
            ? ["/c", "echo benchmark-ok", "--api-key", "super-secret"]
            : ["-c", "printf benchmark-ok", "--api-key", "super-secret"];

        var result = await executor.RunAsync(toolPath, arguments, null, CancellationToken.None);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains(logger.Messages, message => message.Contains("Benchmark process starting", StringComparison.Ordinal));
        Assert.Contains(logger.Messages, message => message.Contains("[redacted]", StringComparison.Ordinal));
        Assert.Contains(logger.Messages, message => message.Contains("Benchmark process completed", StringComparison.Ordinal));
        Assert.DoesNotContain(logger.Messages, message => message.Contains("super-secret", StringComparison.Ordinal));
    }

    private sealed class StableBenchmarkWorkload : IBenchmarkWorkload
    {
        public BenchmarkDefinition Definition { get; } = new(
            "test.logging",
            "Logging benchmark",
            "Test workload for benchmark logging.",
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
            MaximumMeasuredTrials: 3,
            RepeatVarianceThresholdPercent: 3.0);

        public Task<BenchmarkValidationResult> ValidateAsync(CancellationToken cancellationToken) =>
            Task.FromResult(BenchmarkValidationResult.Success);

        public Task<BenchmarkTrialResult> ExecuteTrialAsync(
            Guid runId,
            int trialNumber,
            bool isWarmup,
            CancellationToken cancellationToken)
        {
            _ = runId;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new BenchmarkTrialResult(
                trialNumber,
                isWarmup,
                true,
                TimeSpan.FromMilliseconds(10),
                new Dictionary<string, double>
                {
                    ["tokens_per_second"] = 100.0
                },
                ExitCode: 0));
        }
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            _ = logLevel;
            _ = eventId;
            ArgumentNullException.ThrowIfNull(formatter);
            Messages.Add(formatter(state, exception));
        }
    }

    private sealed class NullScope : IDisposable
    {
        public static NullScope Instance { get; } = new();

        public void Dispose()
        {
        }
    }
}
