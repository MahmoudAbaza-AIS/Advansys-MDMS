# ADR-0005 Date partitioning; retention disabled until decided

Status: Accepted · Date: 2026-12-10

## Decision
- High-volume tables are range-partitioned: daily for `hes.interval_read` (local date) and `mdm.interval_value`
  (UTC day of `interval_start_utc`); monthly for read batches, register reads, IMD, measurement days and register values.
- PostgreSQL: declarative partitions created ahead by `hes.ensure_partitions` / `mdm.ensure_partitions`
  (no default partition, so a missing partition fails loudly rather than collecting rows that block later splits).
- SQL Server: one partition function/scheme per grain and type, split ahead by `mdm.usp_ensure_partitions` (generated, NOT RUN).
- Oracle: two separate script sets — interval partitioning (requires the separately licensed Partitioning option of
  Enterprise Edition) and a non-partitioned fallback. Neither is assumed licensed (Q-09).
- `mdm.retention_policy` registers every partitioned table with `is_enabled = false`, `keep_days = NULL` and
  `archive_before_drop = true`; a CHECK forbids enabling without a period. No drop job exists. When built, it must
  record archive success before any drop.

## Consequences
Storage grows until retention is decided (SRS OD-09 / Q-05). Partition maintenance must run daily (worker, M3).
