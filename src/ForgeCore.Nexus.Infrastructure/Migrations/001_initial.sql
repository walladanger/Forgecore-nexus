PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS schema_migrations (
    version INTEGER PRIMARY KEY,
    applied_utc TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS devices (
    id TEXT PRIMARY KEY,
    stable_id TEXT NOT NULL UNIQUE,
    display_name TEXT NOT NULL,
    vendor TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS metric_descriptors (
    id TEXT PRIMARY KEY,
    metric_key TEXT NOT NULL UNIQUE,
    display_name TEXT NOT NULL,
    unit TEXT NOT NULL,
    minimum REAL NULL,
    maximum REAL NULL
);

CREATE TABLE IF NOT EXISTS metric_samples (
    id TEXT PRIMARY KEY,
    descriptor_id TEXT NOT NULL,
    device_id TEXT NOT NULL,
    value REAL NOT NULL,
    timestamp_utc TEXT NOT NULL,
    source_kind INTEGER NOT NULL,
    confidence INTEGER NOT NULL,
    source TEXT NOT NULL,
    session_id TEXT NULL,
    FOREIGN KEY(descriptor_id) REFERENCES metric_descriptors(id),
    FOREIGN KEY(device_id) REFERENCES devices(id)
);

CREATE INDEX IF NOT EXISTS ix_metric_samples_timestamp
    ON metric_samples(timestamp_utc);

INSERT OR IGNORE INTO schema_migrations(version, applied_utc)
VALUES (1, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
