# Safety and Validation Requirements

## Configuration transaction

Every setting change must follow:

1. Capability and secret check
2. Preflight
3. Backup
4. Apply
5. Restart minimum required component
6. Read effective value
7. Health check
8. Smoke inference
9. Compare requested and effective values
10. Commit or rollback
11. Audit log

The current Stage 2 implementation enforces this sequence in
`SafeConfigurationTransactionHandler`. Requested and previous setting values are
not written to the audit log.

## Stage 2 activation boundary

The only concrete adapter currently enabled is `nexus-sandbox`. It may write:

- `data/configuration-sandbox/effective-settings.json`
- transaction backup files under `data/configuration-sandbox/backups`

It must not read or write live Ollama, Codex, GPU, driver, service, BIOS,
firmware, or operating-system configuration. Live adapters require a separate
review after the sandbox pipeline passes Windows tests.

## Early-phase exclusions

Do not write:

- GPU voltage
- GPU clocks
- fan curves
- BIOS
- firmware
- driver configuration
- CPU voltage
- memory timings
- operating-system security controls

## Data safety

- Preserve model files.
- Preserve logs.
- Preserve user profiles.
- Do not remove provider data by default.
- Preview support bundles.
- Redact secrets.
- Store credentials in OS credential storage.
- Reject credentials from configuration profiles until OS credential storage exists.

## Metric integrity

Every metric must carry:

- name
- units
- timestamp
- source
- confidence
- actual/reported/inferred/estimated classification
- device identity
- session identity where relevant
