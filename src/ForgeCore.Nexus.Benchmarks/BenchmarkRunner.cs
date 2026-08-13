namespace ForgeCore.Nexus.Benchmarks;

public sealed class BenchmarkRunner(TimeProvider timeProvider)
{
    public async Task<BenchmarkRunResult> RunAsync(
        IBenchmarkWorkload workload,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(workload);

        var definition = workload.Definition;
        ValidateDefinition(definition);

        var runId = Guid.NewGuid();
        var telemetrySessionId = runId;
        var startedAt = timeProvider.GetUtcNow();
        var trials = new List<BenchmarkTrialResult>();

        try
        {
            var validation = await workload.ValidateAsync(cancellationToken).ConfigureAwait(false);
            if (!validation.IsValid)
            {
                return Failed(
                    runId,
                    telemetrySessionId,
                    definition,
                    startedAt,
                    trials,
                    string.Join(" ", validation.Errors));
            }

            for (var warmup = 1; warmup <= definition.WarmupTrials; warmup++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = await workload.ExecuteTrialAsync(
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

                var result = await workload.ExecuteTrialAsync(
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

                if (primaryStatistics.CoefficientOfVariationPercent <= definition.RepeatVarianceThresholdPercent)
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

            return new BenchmarkRunResult(
                runId,
                telemetrySessionId,
                definition,
                BenchmarkRunStatus.Completed,
                startedAt,
                timeProvider.GetUtcNow(),
                trials,
                statistics);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new BenchmarkRunResult(
                runId,
                telemetrySessionId,
                definition,
                BenchmarkRunStatus.Cancelled,
                startedAt,
                timeProvider.GetUtcNow(),
                trials,
                new Dictionary<string, BenchmarkMetricStatistics>(StringComparer.OrdinalIgnoreCase),
                "Benchmark run cancelled.");
        }
        catch (Exception exception)
        {
            return Failed(
                runId,
                telemetrySessionId,
                definition,
                startedAt,
                trials,
                exception.Message);
        }
    }

    private BenchmarkRunResult Failed(
        Guid runId,
        Guid telemetrySessionId,
        BenchmarkDefinition definition,
        DateTimeOffset startedAt,
        IReadOnlyList<BenchmarkTrialResult> trials,
        string error) => new(
            runId,
            telemetrySessionId,
            definition,
            BenchmarkRunStatus.Failed,
            startedAt,
            timeProvider.GetUtcNow(),
            trials,
            new Dictionary<string, BenchmarkMetricStatistics>(StringComparer.OrdinalIgnoreCase),
            error);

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
}
