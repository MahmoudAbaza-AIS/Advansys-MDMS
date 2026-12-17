# Status

Last updated: 2026-12-17 (Phase C group 3 — Measurement data). Revision `0b55cf6` plus uncommitted work.

Every host exists and passes its automated tests. The frontend now runs on the real API for 12 of 19 module
screens (Overview, Master data, Measurement data); the Downstream and Administration groups still read fixtures.
**Delivery (Compose stack, CI, ZIP, Word set) has not started.** Scoring: [gap-matrix.md](gap-matrix.md)
(9 MET · 18 PARTIAL · 5 NOT MET of 32) and the [UI parity matrix](../frontend/ui-parity-matrix.md).

Evidence for this session:
- [baseline-2026-12-16.md](evidence/baseline-2026-12-16.md) (Phase A)
- [phase-b-2026-12-16.md](evidence/phase-b-2026-12-16.md) (Phase B: VEE aligned with `/index.html`; live end-to-end run with 1,805 deliveries acknowledged)
- [phase-c1-overview-2026-12-16.md](evidence/phase-c1-overview-2026-12-16.md) (live 25/25)
- [phase-c2-masterdata-2026-12-17.md](evidence/phase-c2-masterdata-2026-12-17.md) (live 26/26)
- [phase-c3-measurement-2026-12-17.md](evidence/phase-c3-measurement-2026-12-17.md) (live 33/33; Vitest 159/159; Integration 21/21; simulator 50/50; Database 37/37)

## Milestone overview

| Milestone | Status | Evidence (2026-12-17) | Main gaps |
|---|---|---|---|
| M1 Architecture and database | **PARTIAL — nearly complete** | 55 tables (8 `hes` + 47 `mdm`), model `0.2.0-m1b`, 4 generators, `dbtool`; Database tests 37/37, `dbtool check` PASS | Archive job (Q-05 keeps retention off); C4 levels 3–4; sequence diagrams |
| M2 HES simulator | **PARTIAL — code complete** | Service + API + CLI + 10 defect types + events + back-fill + commissioning + commands + manual inject / compose (Q-17); tests 50/50; live runs in Phase B and C1–C3 | Control-UI build not part of `dotnet publish` |
| M3 Backend, worker, integrations | **PARTIAL — code complete** | API endpoints extended in C1–C3 (search, IMD detail, accept / reject, assignees, today); worker loops, mock billing; Integration 21/21; Domain 61/61 (VEE engine); live end-to-end run (Phase B) | UsageCalculator / AuditHash unit tests; sizing / load (decision 12); upgrade path for existing databases (Q-21) |
| M4 Frontend | **PARTIAL — groups 1–3 of 5 done** | Advansys theme (WCAG AA checks), 6 locales, dialogs, typed API; Vitest 159/159, typecheck / lint / build PASS; live checks 25/25, 26/26, 33/33 | Groups 4 (Downstream) and 5 (Administration); Playwright BLOCKED (browser install approval) |
| M5 Deployment, docs, packaging | **NOT STARTED** | — | Full Compose, IIS guide, CI, configuration reference, Word set, release ZIP |

## Known gaps (2026-12-16)

- Frontend: see [ui-parity-matrix.md](../frontend/ui-parity-matrix.md). This covers screens on fixtures, the
  missing backend endpoints (search, IMD detail, measurement reject/accept, estimation method, business date),
  theme and i18n.
- VEE engine (`backend/src/Advansys.Mdms.Domain/Vee`), Estimator, UsageCalculator, AuditHash and the mediator
  have no unit tests.
- No archive/retention job (retention disabled by design until Q-05).
- SQL Server and ODBC paths not run this session; Oracle cannot run under the open-source-only policy.
- Compose = PostgreSQL only; no host Dockerfiles; no IIS/Windows-service guide; no `.github/workflows`.
- `docs/technical/configuration-reference.md` missing (cited by code); technology inventory stale.
- Word deliverables are not in git (prior-delivery copies only in confidential `reference/`).

## Next actions

1. Phase C group 4 (Downstream: usage and billing, interfaces, reports, billing delivery) and group 5 (Administration).
2. Phase D: Compose stack, IIS guide, CI, configuration reference, technology inventory, C4 / sequences.
3. Phase E: Word set, publish document, release ZIP, clean-extract test.
4. Decisions waiting on the SA: manager name and Word template path (Q-02); Playwright browser install; deleting the local test databases; Q-21 (schema upgrade of existing databases).

---

*History below this line is kept as recorded at the time and is superseded by the sections above.*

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

## Local environment notes
- 2026-12-16: container `mdms-db` was **not running** at the start of Phase A, and four MDMS host processes from 2026-12-13 were still running; those processes were stopped. The Docker volume was not touched.

- Container `mdms-mssql-smoke` (SQL Server 2022 Developer, 127.0.0.1:51433, SA password not stored in the repo) holds smoke databases `mdms_smoke1..3`; disposable, not deleted. Stop with `docker stop mdms-mssql-smoke`.
- Dev database container `mdms-db` (port 55432) holds databases `mdms`, `mdms_r2`, `mdms_r3` from session 1 installs. They are disposable but were **not** deleted (deleting data needs approval). To remove: `docker compose -f deploy/docker-compose.yml --env-file deploy/.env down -v` (destroys the volume).
- PostgreSQL roles/logins are cluster-wide; re-running `init` on another database of the same server re-uses them and resets the login passwords from `deploy/.env`.
