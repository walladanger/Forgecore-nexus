# ForgeCore Nexus Implementation Status

**Milestone:** Development milestone 2 / roadmap Phase 1  
**Scope:** Real read-only monitoring and discovery  
**Safety boundary:** No runtime configuration, restarts, downloads, hardware tuning, or destructive actions  
**Status:** Source implementation complete; Windows compilation and runtime verification pending

## Phase 0 foundation retained

- 18 application/library projects and four test projects
- .NET 8, Avalonia, dependency injection, SQLite, and xUnit
- Platform, GPU, runtime, agent, configuration, benchmark, power, and plugin boundaries
- Configuration transaction contracts and early-phase safety exclusions
- Mock telemetry remains available as a non-Windows development fallback

## Development milestone 2 implementation

### Windows system discovery

- Real CPU identity and logical-processor discovery
- Real system RAM total, used, available, and utilization
- Ready storage-volume discovery with format, type, capacity, and available space
- Stable deterministic device identities

### NVIDIA monitoring

- Zero, one, or multiple NVIDIA GPUs
- Stable identity based on NVIDIA GPU UUID
- Model, driver, PCI bus ID, and total VRAM discovery
- GPU utilization
- Used and total VRAM plus computed utilization
- GPU temperature
- Graphics and memory clocks
- Board power
- Negotiated PCIe generation and link width
- Read-only `nvidia-smi --query-gpu` calls only

### Resilience and data

- Provider failures are isolated and reported instead of stopping healthy collectors
- Every sample retains timestamp, units, device, provenance, and confidence
- Samples continue to persist to SQLite
- Phase 0 metric IDs remain compatible with existing Phase 0 databases
- Joined telemetry CSV export includes device, metric, units, source, and confidence

### Runtime and agent discovery

- Ollama installation/process/API availability
- Ollama version and active-model discovery through GET requests
- Codex CLI location and version discovery
- Codex configuration-file location detection without reading its contents

### Interface

- Dynamic per-device metric cards
- 45-sample sparklines
- Hardware, Ollama, Codex, and provider-health summaries
- CSV export action
- Independent topmost compact telemetry widget

## Tests added

- Deterministic device and metric identity
- Backward-compatible Phase 0 metric IDs
- Provider failure isolation
- Windows CPU/RAM discovery and sampling when tests run on Windows
- Ollama API version and active-model parsing
- CSV content and provenance

Existing Phase 0 telemetry, cancellation, SQLite, configuration-state, and safety-policy tests remain.

## Verification completed in Codex

- Parsed all project and Avalonia XML successfully.
- Confirmed every project reference resolves.
- Confirmed all 22 projects remain present in the solution.
- Confirmed Core has no Windows- or Linux-platform project dependency.
- Confirmed obsolete `Lcc.*` project identifiers are absent.
- Confirmed the new runtime/GPU/agent collectors contain no configuration, tuning, restart, or install operation.

## Verification still required on Windows

This Codex Linux environment does not contain the .NET SDK, so it cannot honestly claim:

- NuGet restore
- C# compilation
- xUnit execution
- Avalonia launch
- live validation against Warwick's RTX 3090 and local Ollama/Codex installations

Run:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\scripts\Verify-ForgeCore-Nexus-Development.ps1
.\scripts\Build-Test-ForgeCore-Nexus.ps1
.\scripts\Build-Test-ForgeCore-Nexus.ps1 -RunApp
```

## Expected Windows result

- All 22 projects restore and compile with warnings treated as errors.
- All tests pass.
- Nexus lists the Windows CPU, RAM, ready storage volumes, and every accessible NVIDIA GPU.
- Each GPU displays separate VRAM, utilization, thermal, clock, power, and PCIe cards.
- Ollama and Codex show accurate availability.
- Closing or losing one provider does not stop the others.
- CSV export creates a readable file under `data/exports`.
- The compact widget opens and continues updating independently.

## Next decision gate

Resolve every Windows build or runtime issue before roadmap Phase 2. After this
milestone is proven, the next phase is the safe configuration transaction engine:
preflight, backup, apply, minimum restart, readback, health check, smoke test,
verification, audit, and rollback.
