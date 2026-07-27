# ForgeCore Nexus

**ForgeCore Foundry — Build. Measure. Optimize.**

ForgeCore Nexus is the central desktop application for discovering, monitoring, benchmarking, validating, and optimizing local-AI hardware, models, runtimes, agents, MCP servers, and skills.

This repository contains the Phase 0 foundation, development milestone 2
(roadmap Phase 1: read-only monitoring and discovery), and the Stage 2 safe
configuration foundation:

- C# and .NET 8
- Avalonia desktop UI with MVVM-style view models
- Real Windows CPU, RAM, and storage discovery
- Read-only NVIDIA multi-GPU discovery and telemetry through `nvidia-smi`
- GPU utilization, VRAM, temperature, clocks, board power, and PCIe link reporting
- Dynamic metric cards with short history sparklines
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

The monitoring milestone reads operating-system counters, invokes NVIDIA's
read-only query interface, and performs local Ollama GET requests. Stage 2 adds a
configuration engine, but the only enabled adapter writes to a Nexus-owned
sandbox file. It does not yet modify Ollama, Codex, GPU, service, driver, or
Windows settings.

## Build on Windows

From PowerShell in this folder:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\scripts\Build-Test-ForgeCore-Nexus.ps1
```

To launch after a successful build and test run:

```powershell
.\scripts\Build-Test-ForgeCore-Nexus.ps1 -RunApp
```

If .NET 8 is missing, first run:

```powershell
.\scripts\Setup-ForgeCore-Nexus-Development.ps1 -InstallVisualStudio:$false
```

Visual Studio is optional. The solution can be built entirely from PowerShell and opened in Visual Studio later.

## Documentation

- `docs/HANDOVER_AND_ROADMAP.md`
- `docs/ARCHITECTURE.md`
- `docs/SAFETY_AND_VALIDATION.md`
- `docs/METRICS_CATALOG.md`
- `docs/IMPLEMENTATION_STATUS.md`
- `docs/STAGE_2_SAFE_CONFIGURATION.md`
