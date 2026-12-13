# ADR-0003 Schema generated from one C# logical model

Status: Accepted · Date: 2026-12-10

## Context
The schema must be generated deterministically from one logical model, with source-controlled scripts, keys,
indexes, seed data, grants, partition maintenance and schema versioning, and no hand edits. The prior design used
a Python generator; this build's toolchain is .NET.

## Decision
- The model is C# (`database/model/MdmsModel.cs`) built with a small fluent DSL (`Advansys.Mdms.DbModel`), compiled
  and validated (portability rules) on every generation. C# was chosen so the model is type-checked, testable with
  xUnit and needs no second runtime in CI.
- `dbtool generate` writes `database/generated/{postgresql,sqlserver,oracle,oracle-nopartitioning}/01…05_*.sql`,
  a `SHA256SUMS` manifest per folder, `docs/database/data-dictionary.md` and `docs/database/erd.md`.
  Output depends only on the model (no timestamps, fixed ordering, LF endings).
- `dbtool check` (and the `Committed_generated_files_match_the_model` test) fails on any drift.
- `dbtool init` refuses scripts whose content does not match `SHA256SUMS`, installs in one transaction
  (PostgreSQL), and records model version and script-set hash in `mdm.schema_version`.
- Seed inserts are `INSERT … SELECT … WHERE NOT EXISTS` (idempotent, portable). Natural-key lookups replace hard-coded ids.
- Upgrades (migration scripts between model versions) are not designed yet; `init` refuses non-empty databases.

## Consequences
Changing the schema means changing the model, regenerating and committing both. Upgrade tooling is required
before the first production release (tracked in status.md).
