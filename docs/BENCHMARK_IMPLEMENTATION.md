# Benchmark Implementation

ForgeCore benchmark wave 1 incorporates the approved Phoronix-aligned families through STREAM: llama-bench, vLLM, OpenVINO GenAI, clpeak, cl-mem, Mixbench, and STREAM.

The benchmark engine owns warm-up runs, repeated measured trials, variance-triggered reruns, confidence statistics, and telemetry session identity. Profile adapters keep tool invocation metadata and result parsing separate from the engine.

vLLM profiles allow prefix arguments so a Windows ForgeCore installation can target a runtime hosted through an intermediary environment without hard-coding that host into the benchmark engine.

The Phoronix Test Suite source is used as a methodology and profile reference. ForgeCore does not embed the GPL Phoronix engine.
