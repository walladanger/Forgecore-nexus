# Stage 2 — Safe Configuration Foundation

## Purpose

Stage 2 establishes the transaction and recovery system that every future
runtime or agent adapter must use. A successful file write or exit code is never
treated as proof that a requested setting became effective.

## Required transaction sequence

1. Resolve the requested adapter.
2. Reject unsupported, blocked, duplicate, empty, overlong, or secret-like settings.
3. Run adapter preflight validation.
4. Capture a persistent backup.
5. Apply the smallest requested change.
6. Restart only when the adapter declares it necessary.
7. Read back every effective value.
8. Run adapter health checks.
9. Run an adapter smoke test.
10. Mark the transaction verified or restore the backup.
11. Persist a value-free audit trail.

## Current adapter

`nexus-sandbox` is the only concrete configuration adapter.

It supports sandbox versions of:

- model storage path
- context target
- keep-alive
- parallel request count
- visible GPU selection
- local endpoint
- selected model
- Codex local/hosted profile

The adapter writes only inside the Nexus application data directory. Settings
are serialized to a temporary file and atomically moved into place. Each
transaction receives a persistent backup file, including a checkpoint when no
previous state existed.

## Profiles and audit history

SQLite stores:

- transaction identifier
- adapter identifier
- stage
- lifecycle state
- sanitized diagnostic message
- timestamp
- named configuration profiles and their non-secret settings

Audit events do not store requested values, previous values, or backup contents.

`ConfigurationSecretDetector` is the single credential screen used by the safety
policy, the in-memory profile store, and the SQLite profile store. It rejects
credential-like keys, known provider token prefixes, PEM blocks, JSON web
tokens, hex digests, and long opaque high-entropy tokens. It is a best-effort
screen, not a guarantee: a credential shaped like an ordinary short value can
still pass, so no setting may hold a real credential until Nexus stores secrets
through operating-system credential storage.

## Not enabled

Stage 2 does not yet change:

- Ollama environment variables or model storage
- Codex configuration
- Windows services or process environments
- NVIDIA visibility or driver settings
- GPU clocks, voltage, power limits, or fan curves
- BIOS, firmware, CPU voltage, memory timings, or OS security settings

## Verification gate

Run on Windows:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\scripts\Verify-ForgeCore-Nexus-Development.ps1
.\scripts\Build-Test-ForgeCore-Nexus.ps1
```

No live adapter should be added until the sandbox success, readback-mismatch,
rollback, audit, profile, and secret-rejection tests all pass.
