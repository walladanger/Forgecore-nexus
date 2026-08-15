# ForgeCore Nexus 0.5.0 folder and log layout

ForgeCore Nexus uses one release identity everywhere: `ForgeCore-Nexus-0.5.0`.

## Canonical Windows project layout

```text
D:\CODING PROJECTS\ForgeCore-Nexus-0.5.0\
├── ForgeCore-Nexus-0.5.0-Working-App\
├── ForgeCore-Nexus-0.5.0-Supplemental-History\
└── Artifacts\
```

The working-app folder is authoritative source. Historical scripts, documents, recovered UI work, old ZIPs, and imported material belong under the adjacent supplemental-history folder. Build output belongs under `Artifacts`; it is never mixed into source.

## Canonical logging layout

```text
D:\DEBUGGING LOGS\ForgeCore-Nexus-0.5.0\
├── ForgeCore-Nexus-0.5.0_yyyyMMdd_HHmmss_pid####.log
├── Crashes\
└── Exports\
    ├── ForgeCore-Nexus-0.5.0-Diagnostics-yyyyMMdd_HHmmss.zip
    └── Telemetry\
```

Logging starts on the first line of process entry, before dependency injection or Avalonia. The bootstrap logger records environment and resolved paths, then the normal `Microsoft.Extensions.Logging` pipeline continues in the same session file at `Trace` level. App-domain failures and unobserved task failures are captured before process exit.

If `D:` is unavailable, logs fall back to `%LOCALAPPDATA%\ForgeCore-Nexus-0.5.0\Debugging-Logs`. The fallback is recorded in the session log. `FORGECORE_NEXUS_DEBUG_ROOT` and `FORGECORE_NEXUS_DATA_ROOT` can override the two roots explicitly.

## Runtime data

SQLite telemetry and safe sandbox configuration data live under `%LOCALAPPDATA%\ForgeCore-Nexus-0.5.0\Data`. Keeping mutable data outside the executable directory allows the self-contained build to run from a protected installation folder.
