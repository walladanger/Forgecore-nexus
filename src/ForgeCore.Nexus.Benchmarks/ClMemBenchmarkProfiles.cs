namespace ForgeCore.Nexus.Benchmarks;

public enum ClMemScenario
{
    Read,
    Write,
    Copy
}

public sealed record ClMemProfileOptions(
    string ToolPath,
    ClMemScenario Scenario,
    IReadOnlyList<string>? ToolArguments = null);

public static class ClMemBenchmarkProfiles
{
    public static BenchmarkProfile Create(ClMemProfileOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var key = options.Scenario switch
        {
            ClMemScenario.Read => "read_gbps",
            ClMemScenario.Write => "write_gbps",
            ClMemScenario.Copy => "copy_gbps",
            _ => throw new ArgumentOutOfRangeException(nameof(options))
        };

        var displayName = $"cl-mem {options.Scenario}";
        var definition = new BenchmarkDefinition(
            $"cl-mem.{options.Scenario.ToString().ToLowerInvariant()}",
            displayName,
            "Measures OpenCL memory bandwidth using the read, write, and copy result families in the Phoronix cl-mem profile.",
            "GPU Memory",
            "1.0",
            key,
            [
                new(key, displayName, "GB/s", BenchmarkResultDirection.HigherIsBetter),
                new("duration_seconds", "Trial duration", "s", BenchmarkResultDirection.LowerIsBetter)
            ]);

        return new BenchmarkProfile(
            definition,
            options.ToolPath,
            options.ToolArguments ?? Array.Empty<string>(),
            ClMemBenchmarkParser.Parse);
    }
}
