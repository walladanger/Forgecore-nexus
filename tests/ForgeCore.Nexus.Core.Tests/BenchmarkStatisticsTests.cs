using ForgeCore.Nexus.Benchmarks;

namespace ForgeCore.Nexus.Core.Tests;

public sealed class BenchmarkStatisticsTests
{
    [Fact]
    public void Calculate_ReportsStableSamplesAsHighConfidence()
    {
        var result = BenchmarkStatistics.Calculate(
            "tokens_per_second",
            [100.0, 101.0, 99.0]);

        Assert.Equal(3, result.SampleCount);
        Assert.Equal(100.0, result.Mean, 6);
        Assert.Equal(100.0, result.Median, 6);
        Assert.InRange(result.CoefficientOfVariationPercent, 0.9, 1.1);
        Assert.Equal(BenchmarkConfidence.High, result.Confidence);
    }

    [Fact]
    public void Calculate_ReportsNoisySamplesAsLowConfidence()
    {
        var result = BenchmarkStatistics.Calculate(
            "tokens_per_second",
            [100.0, 120.0, 80.0]);

        Assert.True(result.CoefficientOfVariationPercent > 7.5);
        Assert.Equal(BenchmarkConfidence.Low, result.Confidence);
    }
}
