# ForgeCore Nexus 0.5.1 — functional beta

## Usable now

- Windows CPU, RAM, storage, and NVIDIA multi-GPU discovery and live sampling
- GPU utilization, VRAM, temperature, clocks, board power, and PCIe link telemetry
- One-second SQLite history with CSV export
- Dual-/multi-GPU overlay graphs with real local clock labels
- Per-device metric detail overlay with plain-language explanations
- Compact topmost telemetry widget
- Ollama and Codex read-only discovery
- Seven-family benchmark engine, profile validation, repetitions, variance, and confidence statistics
- Benchmark catalog with clear tool/model prerequisites
- Benchmark configuration, run/stop states, live progress, result statistics, and CSV/JSON export
- Independent resizable metric windows with local-time/value axes, pause/resume, and CSV/JSON export
- Rich hardware inventory views for CPU, GPU, RAM, and storage properties
- Persistent dashboard order, hidden panels, column count, and density controls
- Runtime Control discovery with safe session-owned Ollama launch/stop/restart
- Safe configuration transaction engine restricted to the ForgeCore sandbox
- Pre-UI verbose startup logging, lifecycle logging, crash capture, and diagnostic bundle export

## Deliberate safety and scope boundaries

The release does not change drivers, GPU settings, Windows services, Ollama settings, Codex settings, or operating-system configuration. External benchmark executables and models are not redistributed; a family becomes runnable only after the user supplies its valid tool/profile inputs. Storage and network benchmark families remain outside benchmark wave 1.

## Remaining acceptance work

- Run the packaged app against both physical RTX 3090 cards for an extended session.
- Exercise every external benchmark family with locally installed tools and models.
- Complete a clean-machine ZIP extraction/startup test.
- Add true pointer-drag panel placement and freeform pixel resizing if presets prove insufficient.

## Verification gate

The GitHub Windows workflow restores, builds with warnings treated as errors, runs the full xUnit suite, publishes a self-contained `win-x64` app, and attaches `ForgeCore-Nexus-0.5.1-Windows-x64.zip` to the matching `v0.5.1` prerelease. Live dual-RTX-3090 acceptance still requires running the release on Warwick's desktop.
