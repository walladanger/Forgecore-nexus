using ForgeCore.Nexus.Benchmarks;

namespace ForgeCore.Nexus.Core.Tests;

public sealed class PhoronixBenchmarkProfileTests
{
    [Fact]
    public void BenchmarkPack_ContainsSevenApprovedFamilies()
    {
        Assert.Equal(7, ForgeCoreBenchmarkPack.Families.Count);
        Assert.Contains(ForgeCoreBenchmarkPack.Families, item => item.Id == "stream");
    }

    [Fact]
    public void VllmParser_ReadsThroughputAndLatencyFamilies()
    {
        const string output = """
Throughput: 5.39 requests/s, 4842.16 total tokens/s, 689.76 output tokens/s
Avg latency: 0.185 seconds
10% percentile latency: 0.140 seconds
50% percentile latency: 0.180 seconds
75% percentile latency: 0.205 seconds
90% percentile latency: 0.240 seconds
99% percentile latency: 0.310 seconds
""";

        var metrics = VllmBenchmarkParser.Parse(output);

        Assert.Equal(5.39, metrics["requests_per_second"], 2);
        Assert.Equal(689.76, metrics["output_tokens_per_second"], 2);
        Assert.Equal(0.185, metrics["average_latency_seconds"], 3);
        Assert.Equal(0.310, metrics["p99_latency_seconds"], 3);
    }

    [Fact]
    public void VllmProfile_CanPrefixToolArgumentsForHostedRuntime()
    {
        var profile = VllmBenchmarkProfiles.Create(new VllmProfileOptions(
            "host-tool",
            "NousResearch/Hermes-3-Llama-3.1-8B",
            VllmBenchmarkMode.Throughput,
            TensorParallelSize: 2,
            DatasetName: "sonnet",
            DatasetPath: "/benchmarks/sonnet.txt",
            ToolPrefixArguments: ["prefix-a", "prefix-b"]));

        Assert.Equal("output_tokens_per_second", profile.Definition.PrimaryMetricKey);
        Assert.Equal("prefix-a", profile.ToolArguments[0]);
        Assert.Contains("--tensor-parallel-size", profile.ToolArguments);
        Assert.Contains("2", profile.ToolArguments);
    }

    [Fact]
    public void OpenVinoParser_ReadsThroughputAndFirstTokenLatency()
    {
        const string output = "[ INFO ] [Average] P[0] Input token size: 6, 1st token latency: 53.37 ms/token, 2nd token latency: 37.14 ms/token, 2nd tokens throughput: 26.92 tokens/s";

        var metrics = OpenVinoGenAiBenchmarkProfile.Parse(output);

        Assert.Equal(53.37, metrics["time_to_first_token_ms"], 2);
        Assert.Equal(37.14, metrics["second_token_latency_ms"], 2);
        Assert.Equal(26.92, metrics["tokens_per_second"], 2);
    }

    [Theory]
    [InlineData(ClpeakScenario.GlobalMemoryBandwidth, "      float   : 870.86", "global_memory_gbps", 870.86)]
    [InlineData(ClpeakScenario.TransferWrite, "      enqueueWriteBuffer              : 22.64", "transfer_write_gbps", 22.64)]
    [InlineData(ClpeakScenario.TransferRead, "      enqueueReadBuffer               : 21.83", "transfer_read_gbps", 21.83)]
    [InlineData(ClpeakScenario.KernelLatency, "    Kernel launch latency : 11.80", "kernel_latency_us", 11.80)]
    public void ClpeakParser_ReadsPhoronixResultLines(
        ClpeakScenario scenario,
        string output,
        string key,
        double expected)
    {
        var metrics = ClpeakBenchmarkProfile.Parse(output, scenario);
        Assert.Equal(expected, metrics[key], 2);
    }

    [Fact]
    public void ClMemParser_ReadsReadWriteAndCopyBandwidth()
    {
        const string output = """
write: 512 GB in 2070.7 ms: 247.26 GB/s
read: 512 GB in 1700.0 ms: 301.18 GB/s
copy: 512 GB in 2300.0 ms: 222.61 GB/s
""";

        var metrics = ClMemBenchmarkParser.Parse(output);

        Assert.Equal(247.26, metrics["write_gbps"], 2);
        Assert.Equal(301.18, metrics["read_gbps"], 2);
        Assert.Equal(222.61, metrics["copy_gbps"], 2);
    }

    [Fact]
    public void MixbenchParser_ReadsCudaOperationalIntensityRow()
    {
        const string output = "          256, 256.250, 4.78, 5555.00, 28.07, 256.250, 9.72, 7074.11, 27.61, 128.125, 73.32, 469.08, 3.66, 512.500, 4.87, 14130.75, 27.57, 256.250, 24.18, 1422.11, 5.55";

        var metrics = MixbenchBenchmarkProfile.Parse(output, MixbenchBackend.Cuda);

        Assert.Equal(5555.00, metrics["single_precision_gflops"], 2);
        Assert.Equal(7074.11, metrics["packed_single_precision_gflops"], 2);
        Assert.Equal(469.08, metrics["double_precision_gflops"], 2);
        Assert.Equal(14130.75, metrics["half_precision_gflops"], 2);
        Assert.Equal(1422.11, metrics["integer_giops"], 2);
    }

    [Fact]
    public void StreamParser_ReadsAllFourMemoryKernels()
    {
        const string output = """
Function      Rate (MB/s)   Avg time     Min time     Max time
Copy:       81234.5       0.0029       0.0029       0.0030
Scale:      79001.2       0.0031       0.0030       0.0034
Add:        84500.8       0.0042       0.0041       0.0044
Triad:      83220.4       0.0040       0.0040       0.0041
""";

        var metrics = StreamBenchmarkProfile.Parse(output);

        Assert.Equal(81234.5, metrics["copy_mbps"], 1);
        Assert.Equal(79001.2, metrics["scale_mbps"], 1);
        Assert.Equal(84500.8, metrics["add_mbps"], 1);
        Assert.Equal(83220.4, metrics["triad_mbps"], 1);
    }

    [Fact]
    public void StreamProfile_UsesFiveMeasuredTrialsLikePhoronix()
    {
        var profile = StreamBenchmarkProfile.Create(new StreamProfileOptions("stream-tool", StreamScenario.Triad));

        Assert.Equal(5, profile.Definition.MinimumMeasuredTrials);
        Assert.Equal("triad_mbps", profile.Definition.PrimaryMetricKey);
    }
}
