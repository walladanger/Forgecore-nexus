using System.Globalization;
using System.Text.RegularExpressions;

namespace ForgeCore.Nexus.Benchmarks;

public static partial class ClMemBenchmarkParser
{
    public static Dictionary<string, double> Parse(string output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var metrics = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in MemoryLineRegex().Matches(output))
        {
            if (double.TryParse(match.Groups["value"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                metrics[$"{match.Groups["kind"].Value.ToLowerInvariant()}_gbps"] = value;
            }
        }

        return metrics;
    }

    [GeneratedRegex(@"(?<kind>read|write|copy):\s*[^\r\n:]+:\s*(?<value>[0-9]+(?:\.[0-9]+)?)\s*GB/s", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex MemoryLineRegex();
}
