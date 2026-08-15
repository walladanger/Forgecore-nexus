namespace ForgeCore.Nexus.Benchmarks;

public static class BenchmarkStatistics
{
    public static BenchmarkMetricStatistics Calculate(string metricKey, IReadOnlyList<double> samples)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(metricKey);
        ArgumentNullException.ThrowIfNull(samples);

        if (samples.Count == 0)
        {
            throw new ArgumentException("At least one sample is required.", nameof(samples));
        }

        var ordered = samples.OrderBy(value => value).ToArray();
        var mean = samples.Average();
        var median = Median(ordered);
        var variance = samples.Count > 1
            ? samples.Sum(value => Math.Pow(value - mean, 2)) / (samples.Count - 1)
            : 0d;
        var standardDeviation = Math.Sqrt(variance);
        var coefficientOfVariationPercent = Math.Abs(mean) > double.Epsilon
            ? standardDeviation / Math.Abs(mean) * 100d
            : standardDeviation == 0d ? 0d : double.PositiveInfinity;

        var absoluteDeviations = ordered
            .Select(value => Math.Abs(value - median))
            .OrderBy(value => value)
            .ToArray();
        var medianAbsoluteDeviation = Median(absoluteDeviations);
        var confidenceInterval95HalfWidth = samples.Count > 1
            ? 1.96d * standardDeviation / Math.Sqrt(samples.Count)
            : 0d;

        return new BenchmarkMetricStatistics(
            metricKey,
            samples.Count,
            mean,
            median,
            ordered[0],
            ordered[^1],
            standardDeviation,
            coefficientOfVariationPercent,
            medianAbsoluteDeviation,
            confidenceInterval95HalfWidth,
            ClassifyConfidence(samples.Count, coefficientOfVariationPercent));
    }

    private static double Median(IReadOnlyList<double> ordered)
    {
        var midpoint = ordered.Count / 2;
        return ordered.Count % 2 == 0
            ? (ordered[midpoint - 1] + ordered[midpoint]) / 2d
            : ordered[midpoint];
    }

    private static BenchmarkConfidence ClassifyConfidence(int sampleCount, double coefficientOfVariationPercent)
    {
        if (!double.IsFinite(coefficientOfVariationPercent))
        {
            return BenchmarkConfidence.Low;
        }

        if (sampleCount >= 3 && coefficientOfVariationPercent <= 3d)
        {
            return BenchmarkConfidence.High;
        }

        if (sampleCount >= 3 && coefficientOfVariationPercent <= 7.5d)
        {
            return BenchmarkConfidence.Medium;
        }

        return BenchmarkConfidence.Low;
    }
}
