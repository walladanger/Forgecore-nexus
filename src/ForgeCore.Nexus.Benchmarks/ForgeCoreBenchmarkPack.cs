namespace ForgeCore.Nexus.Benchmarks;

public sealed record BenchmarkFamily(
    string Id,
    string DisplayName,
    string Category,
    string ReferenceProfile,
    IReadOnlyList<string> Scenarios);

public static class ForgeCoreBenchmarkPack
{
    public static IReadOnlyList<BenchmarkFamily> Families { get; } =
    [
        new("llama-bench", "llama.cpp / llama-bench", "LLM Inference", "pts/llama-cpp-2.3.0", ["Generation 128", "Prompt 512", "Prompt 1024", "Prompt 2048"]),
        new("vllm", "vLLM", "LLM Inference", "pts/vllm-1.0.1", ["Throughput", "Latency"]),
        new("openvino-genai", "OpenVINO GenAI", "LLM Inference", "pts/openvino-genai-1.1.0", ["Token throughput", "Time to first token"]),
        new("clpeak", "clpeak", "GPU Compute", "pts/clpeak-1.1.0", ["Global memory", "FP32", "FP64", "Integer", "Integer 24-bit", "Host-to-device", "Device-to-host", "Kernel latency"]),
        new("cl-mem", "cl-mem", "GPU Memory", "pts/cl-mem-1.0.1", ["Read", "Write", "Copy"]),
        new("mixbench", "Mixbench", "GPU Compute", "pts/mixbench-2.0.0", ["OpenCL", "CUDA", "HIP"]),
        new("stream", "STREAM", "System Memory", "pts/stream-1.3.4", ["Copy", "Scale", "Add", "Triad"])
    ];
}
