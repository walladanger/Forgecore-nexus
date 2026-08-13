using ForgeCore.Nexus.Benchmarks;

namespace ForgeCore.Nexus.Core.Tests;

public sealed class LlamaBenchWorkloadTests
{
    [Fact]
    public void TryParseTokensPerSecond_ParsesPhoronixStyleLlamaBenchRow()
    {
        const string output = """
            | model                          | size     | params   | backend | threads | test  | t/s             |
            | llama 8B Q8_0                 | 7.95 GiB | 8.03 B   | CUDA    | 8       | tg128 | 38.52 ± 0.29    |
            """;

        var parsed = LlamaBenchWorkload.TryParseTokensPerSecond(output, out var value);

        Assert.True(parsed);
        Assert.Equal(38.52, value, 6);
    }

    [Fact]
    public void TryParseTokensPerSecond_UsesLastBenchmarkRow()
    {
        const string output = """
            | llama 8B Q8_0 | 7.95 GiB | 8.03 B | CUDA | 8 | pp512 | 1800.10 ± 2.00 |
            | llama 8B Q8_0 | 7.95 GiB | 8.03 B | CUDA | 8 | tg128 | 40.25 ± 0.20 |
            """;

        var parsed = LlamaBenchWorkload.TryParseTokensPerSecond(output, out var value);

        Assert.True(parsed);
        Assert.Equal(40.25, value, 6);
    }

    [Fact]
    public void TryParseTokensPerSecond_RejectsOutputWithoutResultRow()
    {
        var parsed = LlamaBenchWorkload.TryParseTokensPerSecond("no benchmark data", out var value);

        Assert.False(parsed);
        Assert.Equal(0d, value);
    }
}
