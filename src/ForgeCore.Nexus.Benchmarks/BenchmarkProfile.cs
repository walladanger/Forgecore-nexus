namespace ForgeCore.Nexus.Benchmarks;

public sealed record BenchmarkProfile(
    BenchmarkDefinition Definition,
    string ToolPath,
    IReadOnlyList<string> ToolArguments,
    Func<string, IReadOnlyDictionary<string, double>> ParseResults,
    string? ToolDirectory = null);
