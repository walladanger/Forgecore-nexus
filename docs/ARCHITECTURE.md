# Architecture Overview

## Solution projects

```text
src/
├── ForgeCore.Nexus.App
├── ForgeCore.Nexus.Core
├── ForgeCore.Nexus.Contracts
├── ForgeCore.Nexus.Infrastructure
├── ForgeCore.Nexus.Telemetry
├── ForgeCore.Nexus.Configuration
├── ForgeCore.Nexus.Benchmarks
├── ForgeCore.Nexus.Platform.Windows
├── ForgeCore.Nexus.Platform.Linux
├── ForgeCore.Nexus.Gpu.Nvidia
├── ForgeCore.Nexus.Gpu.Amd
├── ForgeCore.Nexus.Runtime.Ollama
├── ForgeCore.Nexus.Runtime.OpenAICompat
├── ForgeCore.Nexus.Runtime.Lemonade
├── ForgeCore.Nexus.Agent.Codex
├── ForgeCore.Nexus.Agent.OpenCode
├── ForgeCore.Nexus.Power
└── ForgeCore.Nexus.PluginHost
```

## Architectural boundaries

- Core contains no platform-specific APIs.
- Hardware access lives in platform or GPU adapters.
- Runtime configuration lives in runtime adapters.
- Agent configuration lives in agent adapters.
- UI consumes contracts and view models.
- SQLite and files live in Infrastructure.
- Configuration changes use transactions.
- Benchmarks reference immutable configuration snapshots.

## First vertical slice

```text
Mock telemetry provider
        ↓
Telemetry sampling service
        ↓
SQLite writer
        ↓
View model
        ↓
Avalonia dashboard card
```

Build this before NVIDIA integration.
