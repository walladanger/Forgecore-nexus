# ForgeCore Nexus 0.5.1 functional-beta sprint

## Completed in source

- PR #4 benchmark engine and PR #5 operational beta consolidated into `main` in stacked order.
- Benchmark Lab configuration, prerequisite validation, run/stop lifecycle, progress states, statistics, and CSV/JSON export.
- Independent resizable metric windows with local-clock and value/unit axes, pause/resume, hardware context, and CSV/JSON export.
- Rich CPU, GPU, RAM, and storage inventory views using provider-supplied identity and properties.
- Persistent dashboard panel ordering, visibility, column count, and compact/comfortable/expanded density presets.
- Runtime Control discovery for Ollama, llama.cpp, vLLM, LM Studio, and configured OpenAI-compatible endpoints.
- Safe Ollama start/stop/restart limited to the process started by ForgeCore in the current session.
- Complete `0.5.1` assembly, executable, database, data, log, export, folder, script, ZIP, and workflow identity.
- Verbose logging remains active from process entry through shutdown.

## Verified locally

- Release restore and build: passed with zero warnings and zero errors.
- Automated tests: 42 passed, 0 failed, 0 skipped.
- Windows desktop startup smoke test: process remained healthy and the 0.5.1 UI rendered.
- Pre-UI session log: created successfully under the documented Local AppData fallback.

## Remaining acceptance work

- Physical dual-RTX-3090 validation is still required on a Windows session where `nvidia-smi` is installed and both cards are visible. The current test session exposed no NVIDIA executable and therefore reported zero GPUs.
- Run all seven external benchmark families with their actual tools, models, datasets, and both target GPUs.
- Complete a clean-machine extraction/startup test of the self-contained Windows x64 ZIP.
- Consider pointer-drag/freeform panel sizing after evaluating the safer persisted ordering and density controls in normal use.
