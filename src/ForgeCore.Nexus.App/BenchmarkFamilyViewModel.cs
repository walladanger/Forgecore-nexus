using ForgeCore.Nexus.Benchmarks;

namespace ForgeCore.Nexus.App;

public sealed record BenchmarkFamilyViewModel(
    string Id,
    string DisplayName,
    string Category,
    string ReferenceProfile,
    string ScenarioSummary,
    string SetupSummary,
    IReadOnlyList<string> Scenarios)
{
    public static BenchmarkFamilyViewModel FromFamily(BenchmarkFamily family) => new(
        family.Id,
        family.DisplayName,
        family.Category,
        family.ReferenceProfile,
        string.Join(" · ", family.Scenarios),
        SetupFor(family.Id),
        family.Scenarios);

    private static string SetupFor(string id) => id switch
    {
        "llama-bench" => "Requires llama-bench.exe plus a local GGUF model. ForgeCore runs warm-up and repeatability trials.",
        "vllm" => "Requires a reachable vLLM installation, model name, dataset, and tensor-parallel setting.",
        "openvino-genai" => "Requires the OpenVINO GenAI benchmark tool and a compatible local model.",
        "clpeak" => "Requires clpeak. Use this to measure OpenCL compute, transfer bandwidth, and launch latency.",
        "cl-mem" => "Requires cl-mem. Measures device memory read, write, and copy throughput.",
        "mixbench" => "Requires a Mixbench CUDA, OpenCL, or HIP executable matching the selected GPU runtime.",
        "stream" => "Requires STREAM. Measures system RAM copy, scale, add, and triad bandwidth.",
        _ => "External benchmark tool installation and a valid profile are required."
    };
}
