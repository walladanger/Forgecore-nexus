PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS schema_migrations (
    version INTEGER PRIMARY KEY,
    applied_utc TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS configuration_audit (
    id TEXT PRIMARY KEY,
    change_set_id TEXT NOT NULL,
    adapter_id TEXT NOT NULL,
    stage INTEGER NOT NULL,
    state INTEGER NOT NULL,
    message TEXT NOT NULL,
    occurred_utc TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS ix_configuration_audit_change_set
    ON configuration_audit(change_set_id, occurred_utc);

CREATE TABLE IF NOT EXISTS configuration_profiles (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    adapter_id TEXT NOT NULL,
    settings_json TEXT NOT NULL,
    created_utc TEXT NOT NULL,
    updated_utc TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS ix_configuration_profiles_name
    ON configuration_profiles(name COLLATE NOCASE);

INSERT OR IGNORE INTO schema_migrations(version, applied_utc)
VALUES (2, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
