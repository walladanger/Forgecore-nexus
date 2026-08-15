# ForgeCore Nexus 0.5.1

**ForgeCore Foundry — Build. Measure. Optimize.**

ForgeCore Nexus is the central desktop application for discovering, monitoring, benchmarking, validating, and optimizing local-AI hardware, models, runtimes, agents, MCP servers, and skills.

Version 0.5.1 is a functional Windows beta built on the Phase 0 foundation,
read-only monitoring milestone, Stage 2 safe configuration foundation, and the
first seven-family benchmark wave:

- C# and .NET 8
- Avalonia desktop UI with MVVM-style view models
- Real Windows CPU, RAM, and storage discovery
- Read-only NVIDIA multi-GPU discovery and telemetry through `nvidia-smi`
- GPU utilization, VRAM, temperature, clocks, board power, and PCIe link reporting
- Dynamic metric cards with short history sparklines
- Multi-device overlay graphs with real local clock labels and per-device details
- Resilient provider isolation so one failed collector does not stop monitoring
- SQLite telemetry history and CSV export
- Independent compact telemetry widget
- Read-only Ollama process/API, version, and active-model discovery
- Read-only Codex CLI, version, and configuration-location discovery
- Mock telemetry fallback on non-Windows development hosts
- Timestamped telemetry contracts with source, confidence, units, and device identity
- SQLite migration and metric persistence
- Safe configuration transaction engine with allowlist and secret rejection
- Preflight, backup, atomic apply, readback, health, smoke test, audit, and rollback
- SQLite configuration audit history and profile persistence
- Nexus-owned sandbox adapter for end-to-end verification without live system writes
- Windows and Linux platform boundaries
- NVIDIA, AMD, runtime, agent, power, benchmark, and plugin project boundaries
- xUnit tests for telemetry, cancellation, configuration states, and SQLite round trips
- Seven benchmark families with warm-ups, repeatability statistics, and confidence scoring
- Verbose logging before UI load through shutdown and diagnostic ZIP export
- Usable Benchmark Lab configuration, run/stop lifecycle, statistics, and CSV/JSON exports
- Independent resizable metric windows with clock/value axes, pause, and CSV/JSON exports
- Rich CPU, GPU, RAM, and storage inventory pages
- Persistent dashboard order, visibility, column count, and density controls
- Runtime Control discovery plus session-scoped safe Ollama start/stop/restart

The monitoring milestone reads operating-system counters, invokes NVIDIA's
read-only query interface, and performs local Ollama GET requests. Stage 2 adds a
configuration engine, but the only enabled adapter writes to a Nexus-owned
sandbox file. It does not yet modify Ollama, Codex, GPU, service, driver, or
Windows settings.

## Canonical Windows folders

- Project: `D:\CODING PROJECTS\ForgeCore-Nexus-0.5.1`
- Working source: `ForgeCore-Nexus-0.5.1-Working-App`
- Supplemental/history: `ForgeCore-Nexus-0.5.1-Supplemental-History`
- Logs: `D:\DEBUGGING LOGS\ForgeCore-Nexus-0.5.1`

Run `Consolidate-ForgeCore-Nexus-0.5.1.ps1` from the release folder to create the
canonical structure and copy recoverable legacy ForgeCore material into the
supplemental-history area without deleting the originals.

## Build on Windows

From PowerShell in this folder:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\scripts\Build-Package-ForgeCore-Nexus-0.5.1.ps1
```

To launch after a successful build and test run:

```powershell
.\scripts\Build-Package-ForgeCore-Nexus-0.5.1.ps1 -RunApp
```

If .NET 8 is missing, first run:

```powershell
.\scripts\Setup-ForgeCore-Nexus-0.5.1-Development.ps1 -InstallVisualStudio:$false
```

Visual Studio is optional. The solution can be built entirely from PowerShell and opened in Visual Studio later.

## Documentation

- `docs/HANDOVER_AND_ROADMAP.md`
- `docs/ARCHITECTURE.md`
- `docs/SAFETY_AND_VALIDATION.md`
- `docs/METRICS_CATALOG.md`
- `docs/IMPLEMENTATION_STATUS.md`
- `docs/STAGE_2_SAFE_CONFIGURATION.md`
- `docs/BENCHMARK_IMPLEMENTATION.md`
- `docs/FOLDER_AND_LOG_LAYOUT_0.5.1.md`
- `docs/RELEASE_0.5.1.md`
