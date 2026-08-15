namespace ForgeCore.Nexus.Benchmarks;

public enum BenchmarkResultDirection
{
    HigherIsBetter,
    LowerIsBetter
}

public enum BenchmarkRunStatus
{
    NotStarted,
    Running,
    Completed,
    Failed,
    Cancelled
}

public enum BenchmarkConfidence
{
    Unknown,
    Low,
    Medium,
    High
}

public sealed record BenchmarkMetricDefinition(
    string Key,
    string DisplayName,
    string Unit,
    BenchmarkResultDirection Direction);

public sealed record BenchmarkDefinition(
    string Id,
    string DisplayName,
    string Description,
    string Category,
    string Version,
    string PrimaryMetricKey,
    IReadOnlyList<BenchmarkMetricDefinition> Metrics,
    int WarmupTrials = 1,
    int MinimumMeasuredTrials = 3,
    int MaximumMeasuredTrials = 7,
    double RepeatVarianceThresholdPercent = 3.0);

public sealed record BenchmarkValidationResult(
    bool IsValid,
    IReadOnlyList<string> Errors)
{
    public static BenchmarkValidationResult Success { get; } = new(true, Array.Empty<string>());

    public static BenchmarkValidationResult Failure(params string[] errors) => new(false, errors);
}

public sealed record BenchmarkTrialResult(
    int TrialNumber,
    bool IsWarmup,
    bool Succeeded,
    TimeSpan Duration,
    IReadOnlyDictionary<string, double> Metrics,
    int? ExitCode = null,
    string? StandardOutput = null,
    string? StandardError = null,
    string? Error = null);

public sealed record BenchmarkMetricStatistics(
    string MetricKey,
    int SampleCount,
    double Mean,
    double Median,
    double Minimum,
    double Maximum,
    double StandardDeviation,
    double CoefficientOfVariationPercent,
    double MedianAbsoluteDeviation,
    double ConfidenceInterval95HalfWidth,
    BenchmarkConfidence Confidence);

public sealed record BenchmarkRunResult(
    Guid RunId,
    Guid TelemetrySessionId,
    BenchmarkDefinition Definition,
    BenchmarkRunStatus Status,
    DateTimeOffset StartedAt,
    DateTimeOffset CompletedAt,
    IReadOnlyList<BenchmarkTrialResult> Trials,
    IReadOnlyDictionary<string, BenchmarkMetricStatistics> Statistics,
    string? Error = null);

public interface IBenchmarkWorkload
{
    BenchmarkDefinition Definition { get; }

    Task<BenchmarkValidationResult> ValidateAsync(CancellationToken cancellationToken);

    Task<BenchmarkTrialResult> ExecuteTrialAsync(
        Guid runId,
        int trialNumber,
        bool isWarmup,
        CancellationToken cancellationToken);
}
