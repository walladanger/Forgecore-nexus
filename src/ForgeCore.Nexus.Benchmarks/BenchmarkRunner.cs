using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ForgeCore.Nexus.Benchmarks;

public sealed partial class BenchmarkRunner
{
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<BenchmarkRunner> _logger;

    public BenchmarkRunner(TimeProvider timeProvider)
        : this(timeProvider, NullLogger<BenchmarkRunner>.Instance)
    {
    }

    public BenchmarkRunner(TimeProvider timeProvider, ILogger<BenchmarkRunner> logger)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<BenchmarkRunResult> RunAsync(
        IBenchmarkWorkload workload,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(workload);

        var definition = workload.Definition;
        ValidateDefinition(definition);

        var runId = Guid.NewGuid();
        var telemetrySessionId = runId;
        var startedAt = _timeProvider.GetUtcNow();
        var trials = new List<BenchmarkTrialResult>();

        BenchmarkRunStarting(
            _logger,
            runId,
            definition.Id,
            definition.DisplayName,
            telemetrySessionId);
        BenchmarkRunPlan(
            _logger,
            runId,
            definition.Id,
            definition.WarmupTrials,
            definition.MinimumMeasuredTrials,
            definition.MaximumMeasuredTrials,
            definition.RepeatVarianceThresholdPercent);

        try
        {
            var validation = await workload.ValidateAsync(cancellationToken).ConfigureAwait(false);
            if (!validation.IsValid)
            {
                var validationError = string.Join(" ", validation.Errors);
                BenchmarkValidationFailed(_logger, runId, definition.Id, validationError);
                return Failed(
                    runId,
                    telemetrySessionId,
                    definition,
                    startedAt,
                    trials,
                    validationError);
            }

            BenchmarkValidationSucceeded(_logger, runId, definition.Id);

            for (var warmup = 1; warmup <= definition.WarmupTrials; warmup++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = await ExecuteLoggedTrialAsync(
                    workload,
                    definition,
                    runId,
                    warmup,
                    true,
                    cancellationToken).ConfigureAwait(false);
                trials.Add(result);

                if (!result.Succeeded)
                {
                    return Failed(
                        runId,
                        telemetrySessionId,
                        definition,
                        startedAt,
                        trials,
                        result.Error ?? "A warm-up trial failed.");
                }
            }

            var measuredTrialNumber = 0;
            while (measuredTrialNumber < definition.MaximumMeasuredTrials)
            {
                measuredTrialNumber++;
                cancellationToken.ThrowIfCancellationRequested();

                var result = await ExecuteLoggedTrialAsync(
                    workload,
                    definition,
                    runId,
                    measuredTrialNumber,
                    false,
                    cancellationToken).ConfigureAwait(false);
                trials.Add(result);

                if (!result.Succeeded)
                {
                    return Failed(
                        runId,
                        telemetrySessionId,
                        definition,
                        startedAt,
                        trials,
                        result.Error ?? "A measured trial failed.");
                }

                if (measuredTrialNumber < definition.MinimumMeasuredTrials)
                {
                    continue;
                }

                var primarySamples = GetMetricSamples(
                    trials,
                    definition.PrimaryMetricKey);
                var primaryStatistics = BenchmarkStatistics.Calculate(
                    definition.PrimaryMetricKey,
                    primarySamples);
                var shouldRunAnotherTrial =
                    primaryStatistics.CoefficientOfVariationPercent > definition.RepeatVarianceThresholdPercent;

                BenchmarkRepeatabilityEvaluated(
                    _logger,
                    runId,
                    definition.Id,
                    measuredTrialNumber,
                    primaryStatistics.SampleCount,
                    primaryStatistics.CoefficientOfVariationPercent,
                    definition.RepeatVarianceThresholdPercent,
                    shouldRunAnotherTrial);

                if (!shouldRunAnotherTrial)
                {
                    break;
                }
            }

            var statistics = definition.Metrics
                .Select(metric => new
                {
                    metric.Key,
                    Samples = GetMetricSamples(trials, metric.Key)
                })
                .Where(item => item.Samples.Count > 0)
                .ToDictionary(
                    item => item.Key,
                    item => BenchmarkStatistics.Calculate(item.Key, item.Samples),
                    StringComparer.OrdinalIgnoreCase);

            var completedAt = _timeProvider.GetUtcNow();
            var measuredTrialCount = trials.Count(trial => !trial.IsWarmup);
            var primaryConfidence = statistics.TryGetValue(definition.PrimaryMetricKey, out var finalPrimaryStatistics)
                ? finalPrimaryStatistics.Confidence.ToString()
                : BenchmarkConfidence.Unknown.ToString();
            BenchmarkRunCompleted(
                _logger,
                runId,
                definition.Id,
                measuredTrialCount,
                trials.Count,
                (completedAt - startedAt).TotalSeconds,
                primaryConfidence);

            return new BenchmarkRunResult(
                runId,
                telemetrySessionId,
                definition,
                BenchmarkRunStatus.Completed,
                startedAt,
                completedAt,
                trials,
                statistics);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            var completedAt = _timeProvider.GetUtcNow();
            BenchmarkRunCancelled(
                _logger,
                runId,
                definition.Id,
                trials.Count,
                (completedAt - startedAt).TotalSeconds);

            return new BenchmarkRunResult(
                runId,
                telemetrySessionId,
                definition,
                BenchmarkRunStatus.Cancelled,
                startedAt,
                completedAt,
                trials,
                new Dictionary<string, BenchmarkMetricStatistics>(StringComparer.OrdinalIgnoreCase),
                "Benchmark run cancelled.");
        }
        catch (Exception exception)
        {
            BenchmarkRunException(_logger, exception, runId, definition.Id);
            return Failed(
                runId,
                telemetrySessionId,
                definition,
                startedAt,
                trials,
                exception.Message);
        }
    }

    private async Task<BenchmarkTrialResult> ExecuteLoggedTrialAsync(
        IBenchmarkWorkload workload,
        BenchmarkDefinition definition,
        Guid runId,
        int trialNumber,
        bool isWarmup,
        CancellationToken cancellationToken)
    {
        var trialKind = isWarmup ? "warm-up" : "measured";
        BenchmarkTrialStarting(_logger, runId, definition.Id, trialKind, trialNumber);
        var result = await workload.ExecuteTrialAsync(
            runId,
            trialNumber,
            isWarmup,
            cancellationToken).ConfigureAwait(false);

        BenchmarkTrialCompleted(
            _logger,
            runId,
            definition.Id,
            trialKind,
            trialNumber,
            result.Succeeded,
            result.Duration.TotalSeconds,
            result.ExitCode?.ToString(CultureInfo.InvariantCulture) ?? "none",
            result.Metrics.Count);

        if (!result.Succeeded)
        {
            BenchmarkTrialFailed(
                _logger,
                runId,
                definition.Id,
                trialKind,
                trialNumber,
                result.Error ?? "No trial error was provided.");
        }

        return result;
    }

    private BenchmarkRunResult Failed(
        Guid runId,
        Guid telemetrySessionId,
        BenchmarkDefinition definition,
        DateTimeOffset startedAt,
        IReadOnlyList<BenchmarkTrialResult> trials,
        string error)
    {
        var completedAt = _timeProvider.GetUtcNow();
        BenchmarkRunFailed(
            _logger,
            runId,
            definition.Id,
            trials.Count,
            (completedAt - startedAt).TotalSeconds,
            error);

        return new BenchmarkRunResult(
            runId,
            telemetrySessionId,
            definition,
            BenchmarkRunStatus.Failed,
            startedAt,
            completedAt,
            trials,
            new Dictionary<string, BenchmarkMetricStatistics>(StringComparer.OrdinalIgnoreCase),
            error);
    }

    private static List<double> GetMetricSamples(
        IEnumerable<BenchmarkTrialResult> trials,
        string metricKey) => trials
            .Where(trial => !trial.IsWarmup && trial.Succeeded)
            .SelectMany(trial => trial.Metrics
                .Where(metric => string.Equals(metric.Key, metricKey, StringComparison.OrdinalIgnoreCase))
                .Select(metric => metric.Value))
            .ToList();

    private static void ValidateDefinition(BenchmarkDefinition definition)
    {
        if (definition.MinimumMeasuredTrials < 1)
        {
            throw new InvalidOperationException("Minimum measured trials must be at least one.");
        }

        if (definition.MaximumMeasuredTrials < definition.MinimumMeasuredTrials)
        {
            throw new InvalidOperationException("Maximum measured trials cannot be lower than the minimum.");
        }

        if (!definition.Metrics.Any(metric =>
                string.Equals(metric.Key, definition.PrimaryMetricKey, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("The primary metric must be declared in the benchmark definition.");
        }
    }

    [LoggerMessage(EventId = 1000, Level = LogLevel.Information, Message = "Benchmark run {RunId} started for {BenchmarkId} ({DisplayName}) with telemetry session {TelemetrySessionId}.")]
    private static partial void BenchmarkRunStarting(ILogger logger, Guid runId, string benchmarkId, string displayName, Guid telemetrySessionId);

    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Benchmark run {RunId} plan for {BenchmarkId}: warmupTrials={WarmupTrials}, minimumMeasuredTrials={MinimumMeasuredTrials}, maximumMeasuredTrials={MaximumMeasuredTrials}, repeatVarianceThresholdPercent={RepeatVarianceThresholdPercent}.")]
    private static partial void BenchmarkRunPlan(ILogger logger, Guid runId, string benchmarkId, int warmupTrials, int minimumMeasuredTrials, int maximumMeasuredTrials, double repeatVarianceThresholdPercent);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Information, Message = "Benchmark run {RunId} validation succeeded for {BenchmarkId}.")]
    private static partial void BenchmarkValidationSucceeded(ILogger logger, Guid runId, string benchmarkId);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Warning, Message = "Benchmark run {RunId} validation failed for {BenchmarkId}: {ValidationError}")]
    private static partial void BenchmarkValidationFailed(ILogger logger, Guid runId, string benchmarkId, string validationError);

    [LoggerMessage(EventId = 1004, Level = LogLevel.Information, Message = "Benchmark run {RunId} starting {TrialKind} trial {TrialNumber} for {BenchmarkId}.")]
    private static partial void BenchmarkTrialStarting(ILogger logger, Guid runId, string benchmarkId, string trialKind, int trialNumber);

    [LoggerMessage(EventId = 1005, Level = LogLevel.Information, Message = "Benchmark run {RunId} completed {TrialKind} trial {TrialNumber} for {BenchmarkId}: succeeded={Succeeded}, durationSeconds={DurationSeconds}, exitCode={ExitCode}, metricCount={MetricCount}.")]
    private static partial void BenchmarkTrialCompleted(ILogger logger, Guid runId, string benchmarkId, string trialKind, int trialNumber, bool succeeded, double durationSeconds, string exitCode, int metricCount);

    [LoggerMessage(EventId = 1006, Level = LogLevel.Warning, Message = "Benchmark run {RunId} {TrialKind} trial {TrialNumber} failed for {BenchmarkId}: {Error}")]
    private static partial void BenchmarkTrialFailed(ILogger logger, Guid runId, string benchmarkId, string trialKind, int trialNumber, string error);

    [LoggerMessage(EventId = 1007, Level = LogLevel.Information, Message = "Benchmark run {RunId} repeatability check for {BenchmarkId}: measuredTrials={MeasuredTrials}, sampleCount={SampleCount}, coefficientOfVariationPercent={CoefficientOfVariationPercent}, thresholdPercent={ThresholdPercent}, runAnotherTrial={RunAnotherTrial}.")]
    private static partial void BenchmarkRepeatabilityEvaluated(ILogger logger, Guid runId, string benchmarkId, int measuredTrials, int sampleCount, double coefficientOfVariationPercent, double thresholdPercent, bool runAnotherTrial);

    [LoggerMessage(EventId = 1008, Level = LogLevel.Information, Message = "Benchmark run {RunId} completed for {BenchmarkId}: measuredTrials={MeasuredTrials}, totalTrials={TotalTrials}, durationSeconds={DurationSeconds}, primaryConfidence={PrimaryConfidence}.")]
    private static partial void BenchmarkRunCompleted(ILogger logger, Guid runId, string benchmarkId, int measuredTrials, int totalTrials, double durationSeconds, string primaryConfidence);

    [LoggerMessage(EventId = 1009, Level = LogLevel.Warning, Message = "Benchmark run {RunId} failed for {BenchmarkId}: totalTrials={TotalTrials}, durationSeconds={DurationSeconds}, error={Error}")]
    private static partial void BenchmarkRunFailed(ILogger logger, Guid runId, string benchmarkId, int totalTrials, double durationSeconds, string error);

    [LoggerMessage(EventId = 1010, Level = LogLevel.Warning, Message = "Benchmark run {RunId} cancelled for {BenchmarkId}: totalTrials={TotalTrials}, durationSeconds={DurationSeconds}.")]
    private static partial void BenchmarkRunCancelled(ILogger logger, Guid runId, string benchmarkId, int totalTrials, double durationSeconds);

    [LoggerMessage(EventId = 1011, Level = LogLevel.Error, Message = "Benchmark run {RunId} hit an unhandled exception for {BenchmarkId}.")]
    private static partial void BenchmarkRunException(ILogger logger, Exception exception, Guid runId, string benchmarkId);
}
