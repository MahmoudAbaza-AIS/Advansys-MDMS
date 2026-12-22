# Requirements traceability

Last updated: 2026-12-21 (§0 verdicts reconciled with the gap matrix and publish document). Section 1 added 2026-12-13 (manager decisions MDMS-01…32 from MDC; audit 2026-12-13).

**Implementation status**: NOT STARTED · SCAFFOLD (structure only, no behaviour) · SCHEMA ONLY (tables/constraints exist, no application logic) · PARTIAL · DONE.
**Verification**: PASS · FAIL · BLOCKED · NOT RUN — evidence is in [status.md](status.md). Results from the reference documents are never used as evidence.

Source abbreviations: **Brief** = engagement brief supplied by the user on 2026-12-10 (§ numbers refer to it);
**Arch** = ADV-MDMS-M1-Architecture-and-Database-Design.docx; **Tech** = ADV-MDMS-Technical-Documentation.docx;
**TP** = ADV-MDMS-Test-Plan-and-Report.docx; **SIM** = ADV-MDMS-HES-Simulator-Guide.docx; **UG** = ADV-MDMS-User-Guide.docx;
**ADR-014** = prior-build `docs/adr/ADR-014-plain-ado-net-with-a-shared-dialect-layer.md`.

## 0. Verdicts on 2026-12-21

Evidence: [evidence/release-2026-12-21.md](evidence/release-2026-12-21.md),
[evidence/follow-up-2026-12-21.md](evidence/follow-up-2026-12-21.md) and [gap-matrix.md](gap-matrix.md).
Section 1 keeps the verdicts recorded on 2026-12-13.

**Score 2026-12-21: 17 MET, 15 PARTIAL, 0 NOT MET.** Reconciled on 2026-12-21 with the gap matrix and the publish
document §5 (MDMS-29 corrected from MET to PARTIAL in this table).

| ID | Verdict 2026-12-21 | Note |
|---|---|---|
| MDMS-01 | PARTIAL | Versioned ZIP with manifest and checksums passes clean-extract verification; a clean archive needs a committed tree (owner commit) |
| MDMS-02 | MET | Repository layout and README |
| MDMS-03 | PARTIAL | Per-milestone criteria in [milestone-exit-criteria.md](milestone-exit-criteria.md), confirmed by the owner (Q-23); GitHub Actions run failed on `9b5d0ac`; IIS runtime not run |
| MDMS-04 | PARTIAL | Banned libraries absent; licence check (now failing on unreviewed non-SPDX licences) and SBOM pass. SqlClient SNI licence is proprietary Microsoft terms: owner decision Q-25; Oracle Q-09 |
| MDMS-05 | MET | .NET 10; framework-dependent publish mode recorded |
| MDMS-06 | PARTIAL | In-house mediator with unit tests; API holds no data-access code; simulator provider selectable; architecture test 17/17 (Phase F). Handler SQL through `DbSession` awaits the owner decision in ADR-0009 (a) |
| MDMS-07 | PARTIAL | PostgreSQL, SQL Server and ODBC runtime evidence; Oracle runtime blocked (Q-09) |
| MDMS-08 | MET | Separate worker with ingestion/VEE, events, usage, billing, housekeeping and archive loops |
| MDMS-09 | MET | One database, `hes` and `mdm`, least-privilege identities |
| MDMS-10 | MET | Status-column polling on PostgreSQL and SQL Server |
| MDMS-11 | MET | One row per interval; DST tests |
| MDMS-12 | PARTIAL | Sizing model with a proposed target (N, H owner decisions) and staged benchmark (Phase F); 1,000,000-meter run BLOCKED on hardware |
| MDMS-13 | PARTIAL | Partitioning, daily totals, bulk loading and archive job; Oracle runtime blocked |
| MDMS-14 | MET | Default fleet of 2,000 meters, configurable; demo seed refused in Production |
| MDMS-15 | MET | UTC storage and Africa/Cairo default |
| MDMS-16 | PARTIAL | PostgreSQL and SQL Server suites pass; Oracle blocked |
| MDMS-17 | MET | Simulator service and Vue control page; control page operated in Chrome against its API, scenario `commission-5` changed landing data |
| MDMS-18 | MET | Ten defect types, backfill, events, commands and commissioning; commissioning integration test passed on PostgreSQL and SQL Server |
| MDMS-19 | MET | Vue stack, Advansys theme and Manrope |
| MDMS-20 | MET | ECharts across dashboard, dialogs and reports; units beside the axes, clear of the legends; multi-axis report keeps both axes |
| MDMS-21 | PARTIAL | Six locales and RTL verified in the browser; review packet with 0 missing keys (Phase F); native review BLOCKED on reviewers |
| MDMS-22 | PARTIAL | JWT, Keycloak OIDC and explicit no-auth demo verified; no-auth refused in Production; Entra ID and AD FS configurable and claim-tested, runtime BLOCKED on a test tenant and farm |
| MDMS-23 | PARTIAL | Six roles and editable roles in API and UI; drift test model = code = database (Phase F); approval sheet delivered; matrix approval Q-04 |
| MDMS-24 | MET | Core features in backend and UI |
| MDMS-25 | MET | Billing outbox and mock billing; contract Q-06 |
| MDMS-26 | MET | Manual UI, CSV, XLSX, REST sync and HES commissioning; path count Q-15 |
| MDMS-27 | PARTIAL | Full Compose stack passed; CI job builds it from the Dockerfiles (not yet run, owner push); IIS and service registration BLOCKED (no Windows Server, no elevation) |
| MDMS-28 | PARTIAL | Workflows written; both failures of run 50783714010 reproduced and fixed with regression guards (Phase F); green run BLOCKED on the owner push |
| MDMS-29 | PARTIAL | xUnit, Vitest and Playwright passed locally. Corrected 2026-12-21 from MET. OpenTelemetry out of scope (Q-22). Logging and health re-checked and fixed in Phase F; the Playwright mock job root cause is fixed; green GitHub run BLOCKED on the owner push |
| MDMS-30 | PARTIAL | Markdown, C4 levels 1–4 and sequences; seven Word documents on the Advansys template (Q-02 resolved); exported to PDF with contents page numbers. Saving the contents into the `.docx` is BLOCKED on this machine (Word automation cannot save). Documents use Aptos as the brief requires (Q-24 resolved 2026-12-21) |
| MDMS-31 | MET | Configuration reference |
| MDMS-32 | MET | Technology inventory refreshed |

## 1. Manager decisions (32)

Source: **MDC §1** = `reference/manager-decisions-checklist.md` §1 (supplied by the owner 2026-12-13; IDs
MDMS-01…32 with the evidence each needs). The earlier placeholder IDs MD-01…32 are retired. Verdicts come from
[audit-2026-12-13.md](audit-2026-12-13.md), which splits every multi-part decision; a decision is MET only when
every part has evidence from this build.

| ID | Decision (MDC §1) | Milestone | Covered by | Verdict 2026-12-13 |
|---|---|---|---|---|
| MDMS-01 | Delivery as a versioned ZIP (manifest, checksums, startup guide, no secrets/DBs/caches) | M5 | — | NOT MET |
| MDMS-02 | One repository; root README explains folders and startup | M1 | AR-01 | PARTIAL |
| MDMS-03 | Five milestones with separate exit criteria and evidence | all | AR-27 | PARTIAL |
| MDMS-04 | Free/open-source dependencies; banned libraries absent; commercial editions tracked | all | AR-05, AR-21 | PARTIAL |
| MDMS-05 | .NET 10 LTS; restore/build/startup; publish mode recorded | M1, M5 | AR-02 | PARTIAL |
| MDMS-06 | Clean Architecture, CQRS, in-house mediator | M3 | AR-03, AR-04 | PARTIAL |
| MDMS-07 | ADR-014 data access, per-provider evidence, generated SQL owns schema | M1, M3 | AR-06, AR-07, AR-11 | PARTIAL |
| MDMS-08 | Separate worker service (VEE, usage, billing delivery) | M3 | AR-03, AR-12 | NOT MET |
| MDMS-09 | One database, hes and mdm schemas, restricted runtime identities | M1, M2, M3 | AR-08, AR-09 | PARTIAL |
| MDMS-10 | Portable status-column polling, recovery, no duplicate effect, per provider | M1, M3 | AR-12 | PARTIAL |
| MDMS-11 | One row per interval; register separate; missing ≠ zero | M1, M3 | AR-10 | PARTIAL |
| MDMS-12 | Design for 1,000,000+ meters (sizing model separate from measurement) | M3, M5 | AR-16 | NOT MET |
| MDMS-13 | Partitioning, daily totals, bulk loading, archiving; Oracle variants separate | M1, M3 | AR-10, AR-13 | PARTIAL |
| MDMS-14 | Configurable seed, default 2,000 meters; demo seeding off in production | M2 | AR-15 | NOT MET |
| MDMS-15 | UTC storage, configurable zone (default Africa/Cairo), 23/25-hour days | M1, M3, M4 | AR-14 | PARTIAL |
| MDMS-16 | Configurable providers; PostgreSQL full suite, SQL Server/Oracle smoke, ODBC pair | M1, M3 | AR-07 | PARTIAL |
| MDMS-17 | .NET HES simulator with Vue control page | M2 | AR-22 | NOT MET |
| MDMS-18 | Simulator feeds, ten defects, late/backfill, corrections, events, commissioning, commands | M2 | AR-22 | NOT MET |
| MDMS-19 | Vue 3/TS/Vite/Pinia/PrimeVue, Advansys Light, Manrope, typed data layer | M4 | AR-17 | PARTIAL |
| MDMS-20 | Apache ECharts with units, quality, missing vs zero, accessible alternative | M4 | AR-17 | NOT MET |
| MDMS-21 | Six languages, Arabic/Urdu RTL, native review recorded separately | M4 | AR-18 | PARTIAL |
| MDMS-22 | JWT, Keycloak OIDC, explicit no-auth demo rejected in production | M3, M4 | AR-19 | NOT MET |
| MDMS-23 | Six roles, approved matrix, editable roles, API denial, PII masking | M1, M3, M4 | AR-20 | PARTIAL |
| MDMS-24 | Core MDMS features (functional checklist MDC §2) | M3, M4 | AR-22, AR-23 | NOT MET |
| MDMS-25 | Billing outbox and mock REST receiver, retries, idempotency | M3 | AR-23 | NOT MET |
| MDMS-26 | Master-data entry paths (manual, CSV, XLSX, REST, HES commissioning) | M3, M4 | — | NOT MET (path count Q-15) |
| MDMS-27 | Docker Compose stack and Windows Server/IIS guide | M5 | AR-24 | NOT MET |
| MDMS-28 | GitHub Actions with a real run at the audited revision | M5 | AR-25 | NOT MET |
| MDMS-29 | xUnit, Vitest, Playwright; structured logs, correlation IDs, live/ready | M3, M4, M5 | — | PARTIAL |
| MDMS-30 | Word (Advansys template, Aptos) and Markdown docs, C4 1–4, sequences, user guide, publish guide | M5 | AR-26 | PARTIAL |
| MDMS-31 | Complete configuration reference | M5 | — | NOT MET |
| MDMS-32 | Complete technology and libraries inventory | all | AR-21 | PARTIAL |

## 2. Architecture rules from the engagement brief (AR)

Arch §2.1 rows are listed as secondary corroboration where they exist.

| ID | Rule | Source | Milestone | Implementation path | Acceptance test | Impl. status | Verification |
|---|---|---|---|---|---|---|---|
| AR-01 | One repository: backend/, frontend/, hes-simulator/, database/, docs/, deploy/, .github/workflows/, shared/ | Brief §2 | M1 | repo root | layout review | PARTIAL (frontend/, .github/ not yet created) | — |
| AR-02 | .NET 10 LTS | Brief §2; Arch §2.1 "Runtime" | M1 | `global.json`, `Directory.Build.props` | `dotnet build` (warnings as errors) | DONE | PASS |
| AR-03 | Clean Architecture: Domain, Application, Infrastructure, API; separate Worker, Simulator, Mock Billing hosts | Brief §2; Arch §2.1 | M1 scaffold, M3 | `backend/src/*`, `hes-simulator/src/*` | build; architecture tests (M3) | SCAFFOLD | build PASS |
| AR-04 | CQRS with in-house mediator; testable authorization, validation, transaction boundaries | Brief §2; Arch §2.1; Tech §3.4 | M3 | `Advansys.Mdms.Application` | Application tests (M3) | NOT STARTED | NOT RUN |
| AR-05 | No MediatR, AutoMapper, EF Core, Dapper, FluentAssertions v8 | Brief §2; ADR-014 | all | `Directory.Packages.props` | dependency check in CI (M5) | DONE (none referenced) | manual review only; CI check NOT RUN |
| AR-06 | Plain ADO.NET via Advansys.Data; dialect boundaries for parameters, paging, row claims, generated IDs, bulk | Brief §2; ADR-014 | M1 (PG), M3 | `shared/src/Advansys.Data`, `Advansys.Data.PostgreSql` | `Advansys.Data.Tests`; `PostgreSqlInstallTests` (COPY, RETURNING, claims) | PARTIAL (PostgreSQL only) | PASS (PostgreSQL) |
| AR-07 | Native PostgreSQL, SQL Server, Oracle + ODBC; compile, runtime and ODBC pairs tracked separately | Brief §2 | M3 | `shared/src/Advansys.Data.*` | per-provider smoke tests | PARTIAL (PostgreSQL module only) | SQL Server 2022 generated scripts PASS (smoke, status #15b); SQL Server module, Oracle, ODBC NOT RUN |
| AR-08 | One database with hes and mdm schemas | Brief §2; Arch §4.1 | M1 | `database/generated/*/01_schemas_and_roles.sql` | `dbtool verify`; `Verifier_passes_every_check_on_a_fresh_install` | DONE (PostgreSQL) | PASS (PostgreSQL) |
| AR-09 | Least-privilege identities: setup, API/worker, simulator, reporting | Brief §2; Arch §4.1 | M1 | `04_security.sql`; `PostgreSqlInstaller` logins | `PostgreSqlInstallTests` (42501 denials per login) | DONE (PostgreSQL) | PASS (PostgreSQL) |
| AR-10 | One row per interval plus daily totals | Brief §2; Arch §4.3 | M1 | `mdm.interval_value`, `mdm.measurement_day` | verifier (tables) | SCHEMA ONLY | PASS (schema) |
| AR-11 | Deterministic SQL generation from one logical model: scripts, keys, indexes, seed, grants, partition maintenance, schema versioning; no hand edits | Brief §2; ADR-014 | M1 | `database/model/MdmsModel.cs`, `database/tools/*` | `dbtool check`; `GenerationTests`; `Script_set_rejects_hand_edited_scripts` | PARTIAL (model covers 27 of ~52 tables) | PASS |
| AR-12 | Status-column polling; atomic provider claims; bounded batches; stale-claim recovery; retries; idempotent writes; duplicate-delivery and recovery tests | Brief §2; Arch §4.6 | M1 primitive, M3 | `PostgreSqlDialect.ClaimRows`; `hes.read_batch` status/attempt columns | `Concurrent_workers_claim_disjoint_batches_with_skip_locked` | PARTIAL (claim primitive) | PASS (claim); recovery/retry NOT RUN |
| AR-13 | Date partitioning, bulk loading, partition archiving; destructive retention off by default; no drop before recorded archive; Oracle Partitioning vs fallback kept separate | Brief §2; Arch §4.5, §7 | M1 | `03_partitions.sql` (PG functions), `mdm.retention_policy`, `database/generated/oracle*` | partition routing, back-dated partition, retention CHECK tests | PARTIAL (create + bulk load; no archive/drop yet) | PASS (PostgreSQL create/route); archive NOT STARTED |
| AR-14 | UTC storage; configurable business time zone default Africa/Cairo; local-day and DST tests | Brief §2; Arch §2.1 | M1, M3 | `Domain/Time/LocalCalendar.cs`; `app_setting display.time_zone` | `LocalCalendarTests` (8 tests, 92/100-interval days) | PARTIAL (domain; configuration wiring in M3) | PASS (Windows 11 dev host tz data) |
| AR-15 | Deterministic seed generation, default 2,000 meters, smaller fixtures | Brief §2; SIM §7 | M2 | hes-simulator | M2 tests | NOT STARTED | NOT RUN |
| AR-16 | Design for 1,000,000+ meters; estimates distinct from measurements | Brief §2; Arch §4.5 | M3, M5 | — | load test | NOT STARTED | NOT RUN |
| AR-17 | Vue 3, TypeScript, Vite, Pinia, PrimeVue, ECharts; Advansys Light palette; Manrope (app), Aptos (Word) | Brief §2 | M4, M5 | frontend/ | Vitest, Playwright | NOT STARTED | NOT RUN |
| AR-18 | Six locales; RTL for Arabic and Urdu; key parity; native review labelled | Brief §2 | M4 | frontend/ | locale parity check | NOT STARTED | NOT RUN |
| AR-19 | JWT, OIDC (Keycloak reference, Entra/ADFS), no-auth only for explicit local demo; rejected in production | Brief §2; Tech §6.1 | M3 | API | auth tests | NOT STARTED | NOT RUN |
| AR-20 | Backend-enforced permissions; six SRS roles and matrix seeded from references; admin-editable | Brief §2; UG §1.5 | M1 seed, M3 | `mdm.app_role`, `app_permission`, `role_permission (origin)` | verifier (6 roles, grants PROPOSED) | PARTIAL (seed; matrix PROPOSED, Q-04) | PASS (seed) |
| AR-21 | Free/open-source dependencies, pinned, licences documented; DB editions and drivers separate | Brief §2 | all | `Directory.Packages.props`; `docs/technical/technology-inventory.md` | licence check in CI (M5) | PARTIAL | licences read from package metadata; CI NOT RUN |
| AR-22 | HES simulator: synthetic data, ten defects, late/backfill/corrections, events, commissioning, simulated commands only | Brief §3 M2; SIM §5–6 | M2 | `hes-simulator/` | M2 acceptance | SCAFFOLD | NOT RUN |
| AR-23 | Mock billing, retries, receiver idempotency; no exactly-once claim | Brief §3 M3 | M3 | `Advansys.Mdms.MockBilling` | billing retry tests | SCAFFOLD | NOT RUN |
| AR-24 | Docker Compose (PostgreSQL), demo profile; IIS + Windows service publish; scripts | Brief §3 M5 | M1 (db), M5 | `deploy/docker-compose.yml` | Compose deployment test | PARTIAL (db service) | db service PASS (dev) |
| AR-25 | GitHub Actions: builds, PostgreSQL tests, frontend, browser, dependency/licence checks, SBOM; no push without approval | Brief §3 M5 | M5 | `.github/workflows/` | — | NOT STARTED | NOT RUN |
| AR-26 | Markdown/diagram sources; Word deliverables from the Advansys template | Brief §3 M5 | M5 | `docs/` | — | DONE (template supplied 2026-12-21; `tools/docs/build_word.py`) | PARTIAL (generated; Word layout NOT RUN) |
| AR-27 | Traceability, open decisions, status and CLAUDE.md maintained | Brief §4 | all | `docs/project/*`, `CLAUDE.md` | review | DONE (session 1) | — |
| AR-28 | No production services, real data or live device commands | Brief §4 | all | policy | review | Complied | — |

## 3. SRS requirements (37 IDs — all *secondary-derived*)

The SRS is missing. IDs and short titles below come from **TP §8** (traceability table); where Arch §4.4 also
maps the ID to design elements it is cited. Wording, priority and acceptance criteria are unconfirmed.

| ID | Title (from TP §8) | Source | Milestone | Implementation path | Acceptance test | Impl. status | Verification |
|---|---|---|---|---|---|---|---|
| FR-MDM-001 | Unique meter record | TP §8; Arch §4.4 | M1/M3 | `mdm.device` unique meter_no, serial_no | DB constraint test (M1b); import test (M3) | SCHEMA ONLY | NOT RUN |
| FR-MDM-002 | Device configuration and channels | TP §8; Arch §4.4 | M1/M3 | `device_config`, `config_channel` (seeded, A-03), `measuring_component` | verifier seed counts | SCHEMA ONLY | PASS (seed) |
| FR-MDM-003 | Service points and service type | TP §8; Arch §4.4 | M1/M3 | `mdm.service_point` | M3 | SCHEMA ONLY | NOT RUN |
| FR-MDM-004 | Installation, removal, exchange | TP §8; Arch §4.4 | M3 | `mdm.install_event` (period CHECK) | overlap unit test (M3) | SCHEMA ONLY | NOT RUN |
| FR-MDM-005 | History of meter / service-point relations | TP §8 | M3 | `install_event` effective dating | M3 | SCHEMA ONLY | NOT RUN |
| FR-MDM-006 | Mandatory fields and validation; imports | TP §8; Arch §4.4 | M1/M3 | NOT NULL + CHECK constraints; import validation (M3) | `Check_constraints_reject_invalid_codes` | PARTIAL (DB constraints) | PASS (DB level) |
| FR-MEAS-001 | Accept data from approved sources | TP §8; Arch §4.4 | M1/M3 | `hes` landing + `hes_writer` login | `Hes_login_lands_a_batch_with_binary_copy…` | PARTIAL (landing) | PASS (landing) |
| FR-MEAS-002 | Store as initial measurement data | TP §8; Arch §4.4 | M3 | `mdm.imd` | M3 pipeline test | SCHEMA ONLY | NOT RUN |
| FR-MEAS-003 | Interval and register reading types | TP §8; Arch §4.4 | M3 | channel_kind I/S; `interval_value`, `register_value` | M3 | SCHEMA ONLY | NOT RUN |
| FR-MEAS-004 | Timestamp, value, unit, quality | TP §8 | M3 | UTC columns, uom, quality V/E/D/R/P | M3 | SCHEMA ONLY | NOT RUN |
| FR-MEAS-005 | Duplicate detection | TP §8; Arch §4.4 | M3 | `mdm.inbound_message`, `payload_hash` | duplicate-delivery test (M3) | SCHEMA ONLY | NOT RUN |
| FR-MEAS-006 | Ingestion outcome and source | TP §8; Arch §4.4 | M3 | `read_batch.status`, `imd.status`, `source_system` | M3 | SCHEMA ONLY | NOT RUN |
| FR-MEAS-007 | Reprocessing | TP §8; Arch §4.4 | M3 | `imd.reprocess_count`, `measurement_day.version_no` | M3 | SCHEMA ONLY | NOT RUN |
| FR-VEE-001 | Configurable validation rules | TP §8; Arch §4.4 | M1b/M3 | `vee_rule_set`, `vee_rule` (next increment) | M3 | NOT STARTED | NOT RUN |
| FR-VEE-002 | Exceptions on failure | TP §8; Arch §4.4 | M1b/M3 | `vee_exception` (next increment) | M3 | NOT STARTED | NOT RUN |
| FR-VEE-003 | Estimation | TP §8; Arch §4.4 | M3 | estimator; `interval_change` | M3 | NOT STARTED | NOT RUN |
| FR-VEE-004 | Authorised editing with history | TP §8; Arch §4.4 | M3 | `interval_change` (next increment) | M3 | NOT STARTED | NOT RUN |
| FR-VEE-005 | Review, assign, resolve exceptions | TP §8; Arch §4.4 | M3/M4 | exception workflow | M3 | NOT STARTED | NOT RUN |
| FR-VEE-006 | Quality states | TP §8; Arch §4.4 | M1/M3 | quality CHECK V/E/D/R/P | M3 | SCHEMA ONLY | NOT RUN |
| FR-VEE-007 | Rule sequence and eligibility | TP §8; Arch §4.4 | M3 | rule sequence (Q-07) | M3 | NOT STARTED | NOT RUN |
| FR-OPS-001 | Search and review | TP §8 | M4 | frontend | Playwright | NOT STARTED | NOT RUN |
| FR-OPS-002 | Display values, units, period, quality | TP §8 | M4 | frontend | Playwright | NOT STARTED | NOT RUN |
| FR-OPS-003 | Operational views | TP §8 | M3/M4 | dashboard queries | Playwright | NOT STARTED | NOT RUN |
| FR-OPS-004 | Reports and exports (TBD in SRS per TP) | TP §8 | M3/M4 | reports | — | NOT STARTED | NOT RUN |
| FR-OPS-005 | Role-based visibility | TP §8; Arch §4.4 | M1/M3/M4 | roles, permissions, masked views | `Reporting_login_sees_masked_personal_data_only` | PARTIAL (DB masking) | PASS (DB level) |
| FR-OUT-001 | Outputs to downstream systems (TBD in SRS per TP) | TP §8; Arch §4.4 | M3 | billing outbox (Q-06) | M3 | NOT STARTED | NOT RUN |
| FR-OUT-002 | Usage calculation (TBD in SRS per TP) | TP §8 | M3 | usage + TOU | M3 | NOT STARTED | NOT RUN |
| FR-OUT-003 | Delivery status and safe retry | TP §8 | M3 | outbox, idempotency | M3 | NOT STARTED | NOT RUN |
| NFR-SEC-001 | Approved identity provider | TP §8 | M3 | auth modes | M3 | NOT STARTED | NOT RUN |
| NFR-SEC-002 | Protection in transit and at rest | TP §8 | M5 | TLS, DB encryption | installation checklist | NOT STARTED | NOT RUN |
| NFR-SEC-003 | Security and change logging | TP §8; Arch §4.4 | M1b/M3 | `audit_log` hash chain (next increment) | M3 | NOT STARTED | NOT RUN |
| NFR-AV-001 | Availability target (TBD per TP) | TP §8 | M5 | health checks, multiple workers | — | NOT STARTED | NOT RUN |
| NFR-PERF-001 | Performance targets (TBD per TP) | TP §8 | M3/M5 | — | load test | NOT STARTED | NOT RUN |
| NFR-SCAL-001 | Sizing for meter count | TP §8 | M1/M3 | partitioning, claims, bulk COPY | partition tests; load test | PARTIAL (partitioning) | PASS (partition create/route only) |
| NFR-RES-001 | Backup, restore, RPO/RTO | TP §8 | M5 | operations guide | restore test | NOT STARTED | NOT RUN |
| NFR-USE-001 | Understandable statuses and messages | TP §8 | M4 | six locales | UAT | NOT STARTED | NOT RUN |
| NFR-MAINT-001 | Change history of rules and settings | TP §8; Arch §4.4 | M1/M3 | generated DDL single source, `schema_version`; rule-set versions (M3) | `dbtool check`; verifier | PARTIAL | PASS (schema versioning) |

## 4. Simulator defect types (SIM §5 — secondary; original HTML simulator missing)

| # | Defect | Expected MDMS rule (per SIM §5) | Behaviour confirmed by primary source? | Milestone | Status |
|---|---|---|---|---|---|
| 1 | Missing intervals | MISS | No (Q-07) | M2/M3 | NOT STARTED |
| 2 | Spike | SPK | No — spike factor 20–60 from SIM only | M2/M3 | NOT STARTED |
| 3 | Negative value | NEG | No | M2/M3 | NOT STARTED |
| 4 | Zero day | ZERO | No | M2/M3 | NOT STARTED |
| 5 | Wrong unit | UOM | No | M2/M3 | NOT STARTED |
| 6 | Duplicate message | duplicate detection (DUPLICATE or new version) | No — outcome for "same content, new ID" unclear | M2/M3 | NOT STARTED |
| 7 | Malformed payload | CNT, DEV | No — "cuts interval list or renames a channel" | M2/M3 | NOT STARTED |
| 8 | Unknown meter | DEV | No | M2/M3 | NOT STARTED |
| 9 | Register decrease | REG | No — rollover vs decrease rule unclear | M2/M3 | NOT STARTED |
| 10 | Register/interval mismatch | SUM | No — tolerance unknown | M2/M3 | NOT STARTED |
