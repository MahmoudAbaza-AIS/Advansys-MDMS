# Status

Last updated: 2026-12-13 (frontend session). Current milestone: **M1 still in progress**; **M4a frontend first increment started** (mock UI).

## Milestone overview

| Milestone | Scope (brief §3) | Status |
|---|---|---|
| M1 Architecture and database | Scaffold, ADRs, traceability, logical model, generated DDL, data dictionary, ERD, C4, seed, partitions, grants, reproducible init, Advansys.Data + PostgreSQL path | **IN PROGRESS** — M1a done (see below); M1b next |
| M2 HES simulator | Service, CLI/API, Vue control page, ten defects, late/backfill/corrections, events, commissioning, simulated commands | NOT STARTED (host scaffold only) |
| M3 Backend, worker, integrations | Thin vertical slice, then full scope | NOT STARTED (host scaffolds only) |
| M4 Frontend | Role-based workflows, six locales, RTL | **IN PROGRESS** — M4a shell/dashboard/ingestion mock (see docs/frontend/) |
| M5 Deployment, docs, packaging | Compose, IIS/Windows service, CI, Word deliverables, release ZIP | NOT STARTED (db Compose service only) |

## M1a — delivered in session 1

- Repository, .NET 10 solution (`Advansys.Mdms.slnx`, 15 projects), central pinned packages, warnings-as-errors.
- `Advansys.Data`: dialect interface, `@name` parameter rewriter (literals/comments/casts aware, list expansion, positional ODBC mode), record mapper, sessions/transactions, `InsertReturningId`, `ClaimAsync`, bulk-load contract.
- `Advansys.Data.PostgreSql`: dialect (`RETURNING`, `LIMIT/OFFSET`, `FOR UPDATE SKIP LOCKED` claims), binary `COPY` bulk loader, script splitter.
- Logical model `database/model/MdmsModel.cs` — **PARTIAL**: 27 tables (4 hes, 23 mdm) of the ~52 in the reference design; validator (≤30-char identifiers, snake_case, `_utc` suffix, partition key in PK/unique, FK rules).
- Generators: PostgreSQL, SQL Server, Oracle (Partitioning option) and Oracle (non-partitioned); SHA256SUMS manifests; data dictionary and Mermaid ERD.
- `dbtool` CLI: `generate`, `check` (CI drift gate), `init` (checksum-verified, single-transaction install, schema_version, runtime logins, initial partitions; refuses re-install), `verify` (35 checks).
- Least-privilege identities (`mdm_app`, `hes_writer`, `mdm_reader` + logins `mdms_app`, `mdms_hes`, `mdms_report`; setup identity owns schemas), masked reporting views, SECURITY DEFINER partition functions.
- Domain `LocalCalendar` (local day ↔ UTC, DST-aware interval counts).
- Disposable PostgreSQL via Compose (`deploy/docker-compose.yml`), local env generator, init scripts (bash, PowerShell).
- Project docs: source inventory, traceability, open decisions, this status, CLAUDE.md, README, ADR-0001…0006, initial C4, technology inventory.

## Verification log (session 1)

Environment: Windows 11 Enterprise 10.0.26200, .NET SDK 10.0.300, Docker Desktop 29.10.1 (WSL2), image `postgres:16-alpine`.

| # | Check | Command | Provider / env | Exit | Result | Evidence |
|---|---|---|---|---|---|---|
| 1 | Solution build | `dotnet build Advansys.Mdms.slnx` | — | 0 | **PASS** | 0 warnings, 0 errors (warnings as errors) |
| 2 | Data-layer unit tests | `dotnet test --project shared/tests/Advansys.Data.Tests` | — | 0 | **PASS** | 16 / 16 |
| 3 | Domain unit tests (incl. Cairo DST) | `dotnet test --project backend/tests/Advansys.Mdms.Domain.Tests` | Windows tz data | 0 | **PASS** | 12 / 12; 2026-04-24 = 23 h / 92 q-h, 2026-10-29 = 25 h / 100 q-h |
| 4 | Generation + PostgreSQL integration | `dotnet test --project database/tests/Advansys.Mdms.Database.Tests` | PostgreSQL 16 (Testcontainers, fresh container) | 0 | **PASS** | 21 / 21 (9 generation, 12 integration). First run 19/21: two wrong test expectations corrected (length error 22001 hit before CHECK; one back-dated day needs 3 hes partitions, not 1) — no product change |
| 5 | Regeneration has no unexplained diff | `dbtool generate` then `dbtool check` | — | 0 | **PASS** | "OK: generated files match the model." |
| 6 | Drift detection works | `dbtool check` after a generator change, before regenerating | — | 1 | **PASS** (expected failure) | reported `changed: database/generated/postgresql/03_partitions.sql` and SHA256SUMS |
| 7 | Hand-edit detection | test `Script_set_rejects_hand_edited_scripts` | — | 0 | **PASS** | installer refuses scripts not matching SHA256SUMS |
| 8 | Fresh install, Compose DB | `dbtool init` on `mdms` | PostgreSQL 16, Compose | 0 | **PASS** | 125 partitions; 3 logins |
| 9 | Verify, Compose DB | `dbtool verify` on `mdms` | PostgreSQL 16 | 1 | **FAIL** → fixed | 34/35: `mdm.v_partition` counted index partitions. Generator fixed (`relkind IN ('r','p')`) |
| 10 | Fresh install + verify after fix | `dbtool init` / `verify` on new DB `mdms_r2` | PostgreSQL 16 | 0 / 0 | **PASS** | 35 / 35 checks |
| 11 | Re-install refused | `dbtool init` on `mdms_r2` again | PostgreSQL 16 | 1 | **PASS** (expected refusal) | "already contains an MDMS installation" |
| 12 | Init script end-to-end | `database/scripts/init-local-postgres.sh mdms_r3` | PostgreSQL 16 | 0 | **PASS** | check OK, install, 35/35 checks |
| 13 | Catalog evidence | `psql` in container on `mdms_r3` | PostgreSQL 16 | 0 | **PASS** | hes 4 tables / 61 partitions; mdm 23 tables / 64 partitions / 4 views; 6 roles; proposed grants ADM 19, OPS 7, DQA 4, BIL 3, INT 3, AUD 2; logins mapped to roles; schema_version `0.1.0-m1a` |
| 14 | PowerShell init script | `database/scripts/init-local-postgres.ps1` | — | — | **NOT RUN** | written, not executed |
| 15 | SQL Server install + smoke (first run) | `database/tests/sqlserver/run-smoke.sh` on `mdms_smoke2` | SQL Server 2022 Developer (RTM-CU25, 16.0.4255.1), disposable container `mdms-mssql-smoke`; EULA accepted with owner approval 2026-12-13 | 1 | **FAIL** → test fixed | 01–05 installed (exit 0); 43/45: test insert omitted NOT NULL `read_batch.corr_id` (test-data error, no product change) |
| 15b | SQL Server install + smoke | `run-smoke.sh` on fresh DB `mdms_smoke3` | SQL Server 2022 Developer | 0 | **PASS** | 01–05 installed, seed re-run idempotent, 45/45 checks: 4+23 tables, 7 partitioned, 3 masked views, seed counts, retention off, grants PROPOSED, `usp_ensure_partitions` (21 day / 2 month boundaries, idempotent, bad range rejected, back-dating via EXECUTE AS OWNER), 17 privilege expectations, hes_writer insert/denials, row in correct partition, CHECK 547, masked PII. Empty `RANGE RIGHT FOR VALUES ()` is valid. SQL Server 2019 and 2025 NOT RUN; no C# SQL Server module yet (claims/COPY equivalents NOT RUN) |
| 16 | Oracle scripts execution (both variants) | — | Oracle | — | **NOT RUN** | no Oracle instance available |
| 17 | ODBC | — | — | — | **NOT RUN** | module not implemented |
| 18 | API docs: OpenAPI + Scalar (Mars) | run built API, `curl` `/health/live`, `/openapi/v1.json`, `/docs` | Development and Production environments | 0 | **PASS** | Dev: 200 / 200 (OpenAPI 3.1.1, `/health/live` documented with 200+503) / 200 (`"theme":"mars"`; `scalar.js` 4.7 MB and `scalar.aspnetcore.js` served by the API, no CDN). Production: 200 / 404 / 404. Browser rendering not checked |

Runtime role permissions proven by logging in as each login (integration tests, SQLSTATE 42501 on denial):
hes login cannot read `mdm.*`, cannot delete landing rows, cannot call `mdm.ensure_partitions`; reporting login
cannot read `mdm.account` or `hes.*` and sees NULL personal data through `mdm.v_account`; app login cannot delete
`mdm.interval_value`, change `mdm.schema_version` or create tables. Concurrent claims: two app sessions with open
transactions claimed 12 + 12 of 30 rows with no overlap and no blocking (`SKIP LOCKED`).

## Known gaps (M1 not complete)

- Model lacks VEE rule sets/rules/exceptions/history, device events, remote commands, usage/billing/outbox, interface log, imports, migration batches, job runs, refresh tokens, TOU schedules and the hash-chained audit log.
- No archive/retention job yet (retention is disabled and has no periods, by design until Q-05).
- SQL Server scripts pass a smoke test (2022 only); there is no C# SQL Server provider module yet. Oracle scripts have **not been executed**. Generation is not evidence of parity.
- C4 diagrams are initial (levels 1–2 only).
- Hosts (API, worker, mock billing, simulator) are scaffolds with a liveness endpoint only.
- No CI workflow yet. Frontend M4a mock UI exists under `frontend/` (dashboard + ingestion); real API wiring blocked on M3.
- Frontend docs: `docs/frontend/requirements-traceability.md`, `api-contract-gaps.md`, `implementation-status.md`.

0. **Audit 2026-12-13 corrections** ([audit-2026-12-13.md](audit-2026-12-13.md) §4): root README (all six folders, frontend), technology inventory (npm, SQL Server image, floating tags), milestone exit-criteria document, Q-15.
1. **M1b — complete the model**: add the remaining tables (VEE, exceptions, events/commands incl. four-eyes CHECK, usage/billing outbox, interfaces/imports/jobs, refresh tokens, TOU, audit log with append-only trigger + hash chain), regenerate, extend verifier and integration tests.
2. **SQL Server provider module** (`Advansys.Data.SqlServer`): dialect, `READPAST`/`UPDLOCK` claims, `SqlBulkCopy`, plus a `dbtool init/verify` path; port the PostgreSQL integration tests to SQL Server (Testcontainers.MsSql, same EULA approval).
3. Retention/archive design: archive-before-drop procedure that records success in a table before any drop; keep disabled by default.
4. C4 levels 3–4 and sequence diagrams; ADRs for audit chain and outbox.
5. Then M2 (simulator) per the brief.

## Local environment notes

- Container `mdms-mssql-smoke` (SQL Server 2022 Developer, 127.0.0.1:51433, SA password not stored in the repo) holds smoke databases `mdms_smoke1..3`; disposable, not deleted. Stop with `docker stop mdms-mssql-smoke`.
- Dev database container `mdms-db` (port 55432) holds databases `mdms`, `mdms_r2`, `mdms_r3` from session 1 installs. They are disposable but were **not** deleted (deleting data needs approval). To remove: `docker compose -f deploy/docker-compose.yml --env-file deploy/.env down -v` (destroys the volume).
- PostgreSQL roles/logins are cluster-wide; re-running `init` on another database of the same server re-uses them and resets the login passwords from `deploy/.env`.
