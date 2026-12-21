# Gap matrix — 32 architecture decisions

## Update 2026-12-21

Evidence: [evidence/release-2026-12-21.md](evidence/release-2026-12-21.md). Revision `4bb4c4b` plus uncommitted changes.
The matrix below this section is the 2026-12-16 record. This section replaces its verdicts for the decisions listed.

| # | Part | Verdict 2026-12-21 | Evidence | Remaining |
|---|---|---|---|---|
| 1 | Versioned ZIP + manifest + checksums | PARTIAL | `deploy/scripts/package-release.ps1` and `verify-release.ps1`; clean-extract verification ended with `PASS: release archive verified` | Archive records `workingTreeDirty: true` until the release candidate is committed |
| 3 | M1 Architecture + DB | MET | Archive job with verified-before-drop tests; C4 levels 3–4 and sequence diagrams | Retention periods Q-05 |
| 3 | M4 Frontend | PARTIAL | 23 navigation routes on the real API, Playwright real API 6/6 | Native language review |
| 3 | M5 Deployment / docs / packaging | PARTIAL | Full Compose stack healthy; IIS guide; GitHub Actions workflows; draft Word set; release ZIP | GitHub run, IIS runtime, Word template Q-02, release candidate commit |
| 4 | Every dependency free/OSS, inventoried | PARTIAL | Licence check PASS; CycloneDX SBOM for .NET, frontend and control UI; refreshed technology inventory | SqlClient SNI licence flag; Oracle Q-09 |
| 6 | CQRS + in-house mediator | MET | `MediatorTests` in Domain tests, 83/83 | — |
| 7 | SQL Server provider | MET | Database tests 13/13; application integration 25/25 with `MDMS_IT_PROVIDER=SqlServer` | — |
| 7 | Oracle provider | PARTIAL (BLOCKED by policy) | SQL text unit tests | Runtime blocked pending Q-09 |
| 7 | ODBC provider | MET | 6/6 against PostgreSQL 16.16 through psqlODBC | ODBC against SQL Server NOT RUN; certified pair Q-13 |
| 12 | Designed for 1,000,000+ meters | PARTIAL | [sizing-model.md](../technical/sizing-model.md); benchmark with 2,000 meters | 1,000,000-meter load test NOT RUN |
| 13 | Date partitioning | PARTIAL | PostgreSQL and SQL Server database tests PASS | Oracle runtime |
| 13 | Partition archiving | MET | Worker loop `archive`; tests for disabled policies, verified archive and failed archive; drop requires `ArchiveAllowDrop` | Retention periods Q-05 |
| 16 | Provider configurable; full tests PG, smoke on others | PARTIAL | PostgreSQL and SQL Server integration 25/25 each | Oracle |
| 20 | Apache ECharts | MET | Charts in dashboard, meter, service point, measurement, IMD, exception and usage dialogs, and reports; Playwright chart test | — |
| 21 | Six locales, RTL ar/ur | PARTIAL | Module screens translated; Playwright checked RTL and Arabic-script text on every route in Arabic and Urdu | Native language review |
| 22 | OIDC (Keycloak default) | MET (Keycloak) | Browser authorization code with PKCE against Keycloak 26.4.7; API accepted the token | Entra ID and AD FS NOT RUN |
| 23 | Admin-editable | PARTIAL | Roles screen lists, creates, edits and deletes roles and edits permissions through the API | Matrix approval Q-04 |
| 24 | All of the above in the UI | MET | Usage, interfaces, reports, billing delivery and administration on the real API | — |
| 27 | Docker Compose full stack | MET | API, worker, frontend, HES simulator, mock billing healthy | — |
| 27 | Windows Server / IIS guide | PARTIAL | Guide and service scripts; published processes answered health checks | IIS runtime and service registration NOT RUN |
| 28 | GitHub Actions | PARTIAL | `ci.yml` and `release.yml`; steps passed locally | Run on GitHub NOT RUN |
| 29 | Backend xUnit | MET | Domain 83/83 including usage calculator, audit hash and mediator tests; integration 25/25 | — |
| 29 | Frontend Vitest + Playwright | MET | Vitest 199/199; Playwright mock 3/3, real API 6/6, OIDC 1/1 in installed Chrome | — |
| 30 | Markdown / diagram sources, ADRs | MET | C4 levels 1–4, sequence diagrams, deployment diagram, user guide, deployment guides | — |
| 30 | Word on the Advansys template | PARTIAL | Template supplied (Q-02 resolved); seven documents generated on it by `tools/docs/build_word.py`, including the publish document ADV-MDMS-PUB-001 | Check the layout in Microsoft Word |
| 31 | Configuration Reference | MET | [configuration-reference.md](../technical/configuration-reference.md) | — |
| 32 | Technology & libraries | MET | Inventory refreshed 2026-12-21 with transitive dependencies | — |
| 19 | Advansys Light theme + Manrope | MET | Playwright screenshot `evidence/screenshots/overview-dashboard-en.png` shows "Advansys MDMS" in the Advansys Light theme; contrast tests PASS | Cosmetic: dashboard chart legend overlaps the axis title |

**Score 2026-12-21** (whole decisions; a decision is MET only when every part is MET; parts without a row above keep their 2026-12-16 verdict):

| Verdict | Decisions |
|---|---|
| MET | 2, 5, 8, 9, 10, 11, 14, 15, 19, 20, 24, 25, 31, 32 — **14** |
| PARTIAL | 1, 3, 4, 6, 7, 12, 13, 16, 17, 18, 21, 22, 23, 26, 27, 28, 29, 30 — **18** |
| NOT MET | — **0** |

---

Date: 2026-12-16 (Phase A baseline, updated after Phase B — see [evidence/phase-b-2026-12-16.md](evidence/phase-b-2026-12-16.md), cited as **PB**). Revision `0b55cf6` plus uncommitted Phase A/B changes.
Supersedes the scoring in `audit-2026-12-13.md` and in §5 of the publish pack.

**Verdict rule.**
- **MET**: every part is implemented **and** a check run in this session proves it.
- **PARTIAL**: implemented but not fully proven, or proven but incomplete.
- **NOT MET**: missing.

**Run evidence** refers to the rows of [evidence/baseline-2026-12-16.md](evidence/baseline-2026-12-16.md):
- B1 build
- B2 data tests 40/40
- B4 domain tests 12/12
- B5 simulator tests 40/40
- B6 database tests 37/37
- B7 integration scenarios 17/17
- B8 `dbtool check`
- B9–B15 frontend and control UI checks

`ST:<name>` is a test in `backend/tests/Advansys.Mdms.Integration.Tests/ScenarioTests.cs` that passed in B7.

Fix size: **S** ≤ 1 day · **M** 1–3 days · **L** > 3 days.

## Score

| Verdict | Decisions (whole) |
|---|---|
| MET | 2, 5, 8, 9, 10, 11, 14, 15, 25 — **9** |
| PARTIAL | 3, 4, 6, 7, 13, 16, 17, 18, 19, 20, 21, 22, 23, 24, 26, 29, 30, 32 — **18** |
| NOT MET | 1, 12, 27, 28, 31 — **5** |

## Matrix

| # | Part | Verdict | Evidence | Gap | Fix |
|---|---|---|---|---|---|
| 1 | Versioned ZIP + manifest + checksums | NOT MET | No packaging script. The only zip code is the simulator master-data export (`hes-simulator/src/Advansys.HesSim.Service/Services/MasterDataExporter.cs:74-78`) | Release script; clean-extract test | M |
| 2 | One repo with the six folders | MET | `backend/ frontend/ hes-simulator/ database/ docs/ deploy/` (+ `shared/`, `tools/`); `Advansys.Mdms.slnx`; B1 | README was stale; corrected 2026-12-16 | — |
| 3 | M1 Architecture + DB | PARTIAL | 55-table model (`database/model/MdmsModel.cs`), 4 generators, `dbtool`; B6, B8 | No archive job (see 13); C4 levels 3–4 | S–M |
| 3 | M2 HES simulator | PARTIAL | Service, API, CLI, control UI; B5, B14, B15 | Live end-to-end run not yet repeated (Phase B) | S |
| 3 | M3 Backend / worker / integrations | PARTIAL | 92 endpoints, worker loops, mock billing; B7 17/17 | Live stack run and load proof | M |
| 3 | M4 Frontend | PARTIAL | C1–C3 ([phase-c1](evidence/phase-c1-overview-2026-12-16.md), [phase-c2](evidence/phase-c2-masterdata-2026-12-17.md), [phase-c3](evidence/phase-c3-measurement-2026-12-17.md)): shell, Overview, Master data and Measurement data on the real API (live 25/25 + 26/26 + 33/33, Vitest 159/159); 8 files (groups 4–5) still on fixtures ([ui-parity-matrix](../frontend/ui-parity-matrix.md)) | Phase C groups 4–5 | M |
| 3 | M5 Deployment / docs / packaging | NOT MET | Compose = db only; no CI, IIS guide, Word set or ZIP | Phase D–E | L |
| 4 | Banned libraries absent (MediatR, AutoMapper, FluentAssertions v8, EF Core, Dapper) | MET | Scan of 21 `obj/project.assets.json` files and both npm lockfiles: 0 hits (session command) | No CI licence gate yet (Phase D) | S |
| 4 | Every dependency free/OSS, inventoried | PARTIAL | Packages pinned in `Directory.Packages.props`. Oracle ships no driver (`shared/src/Advansys.Data.Oracle/Advansys.Data.Oracle.csproj`) because Oracle's free driver was declined. SQL Server Developer image is EULA, used for local tests only (owner-approved). Aptos (documents) is a Microsoft font | Full transitive inventory / SBOM (decision 32) | S–M |
| 5 | .NET 10 LTS | MET | `Directory.Build.props:3` `net10.0` for all projects; `global.json` SDK 10.0.300; B1 | Publish mode (framework-dependent or self-contained) to record in Phase E | S |
| 6 | Clean layers, no provider types above Infrastructure | PARTIAL | Domain has no references; Npgsql/SqlClient/Odbc appear only in `backend/src/Advansys.Mdms.Infrastructure/Data/Database.cs:2-5`; B1 | (a) Handler SQL lives in Application through provider-neutral `DbSession` (14 files). (b) Api uses `SqlDb` directly (`Api/Program.cs:117`). (c) HES simulator references `Advansys.Data.PostgreSql` directly (PostgreSQL-only). Record as an ADR or refactor | S (ADR) / L |
| 6 | CQRS + in-house mediator | MET | `Application/Messaging/Mediator.cs`: 38 commands / 49 queries / 89 handlers; exercised by B7 (auth 401/403, validation, audit-chain `ST:U13_audit_chain_verifies_and_detects_tampering`); [ADR-0008](../adr/0008-in-house-mediator.md) written 2026-12-16 | No direct mediator unit tests | S |
| 7 | `Advansys.Data` dialect layer, plain ADO.NET | MET | `shared/src/Advansys.Data/*`; B2 40/40 | — | — |
| 7 | PostgreSQL provider | MET | `shared/src/Advansys.Data.PostgreSql`; B6, B7 | — | — |
| 7 | SQL Server provider | PARTIAL | `shared/src/Advansys.Data.SqlServer`; integration fixture switch `MDMS_IT_PROVIDER` (`MdmsFixture.cs:39`) | Not run this session | S |
| 7 | Oracle provider | PARTIAL (BLOCKED by policy) | `OracleDialect`/`OracleModule` with a site-supplied factory; SQL text unit-tested in B2 | No open-source driver under the OSS-only rule; runtime NOT RUN | — (policy) |
| 7 | ODBC provider | PARTIAL | `shared/src/Advansys.Data.Odbc`; B3 6 tests skipped (NOT RUN) | Run `shared/tests/odbc/run-odbc-tests.sh` | S |
| 7 | Schema owned by generated scripts | MET | `database/generated/{postgresql,sqlserver,oracle,oracle-nopartitioning}` + SHA256SUMS; B8; hand-edit refusal test in B6 | — | — |
| 8 | Separate worker for VEE, usage, billing delivery | MET | `backend/src/Advansys.Mdms.Worker/Loops.cs` (ingestion+VEE, hes-events, usage, billing, housekeeping); PB live run: worker host drained 16,285 landing messages by status polling, calculated 2,000 usage transactions, delivered 1,805 to mock billing (ACKED) | Archive loop missing (tracked under 13) | — |
| 9 | One database, schemas `hes` + `mdm` | MET | 8 `hes` + 47 `mdm` tables in `MdmsModel.cs`; installed and verified in B6 | — | — |
| 10 | Change detection by polling a status column | MET | `hes.read_batch.status` + `SKIP LOCKED` claims (`Loops.cs:172`); B6 concurrent-claims test; `ST:F16_…` reads flow HES → API | — | — |
| 11 | One row per interval | MET | `mdm.interval_value` PK (mc_id, interval_start_utc); `ST:F16_electricity_and_water_reads_flow_from_hes_to_api_with_one_row_per_interval_and_dst_days` | — | — |
| 12 | Designed for 1,000,000+ meters | NOT MET | Design features exist (partitions, bulk COPY, daily totals) but there is no sizing model or load test | Sizing note + simulator load run | M–L |
| 13 | Date partitioning on PG / SQL Server / Oracle | PARTIAL | 10 partitioned tables; PG `ensure_partitions` (B6); SQL Server `usp_ensure_partitions`; Oracle INTERVAL | SQL Server and Oracle not run this session | S |
| 13 | Daily-totals table | MET | `mdm.measurement_day` ("doubles as the daily-totals table", `MdmsModel.cs:491`); B7 | — | — |
| 13 | Bulk loading | MET | `IngestionProcessor` `BulkLoadAsync` (binary COPY); B2/B6 COPY tests; B7 ingestion | — | — |
| 13 | Partition archiving | NOT MET | Tables `partition_archive`, `retention_policy` and a PG drop guard only; no archive job | Archive-before-drop job, disabled by default (Q-05) | M |
| 14 | Seed 2,000 meters, configurable | MET | PB: simulator fleet 2,000 (1,400 E + 600 W, `Simulator:Fleet`) exported and imported through `POST /api/v1/imports` — 1,400 accounts, 2,000 SPs / devices / installations; `MDMS_SEED_METERS` option | Seed script bash-only and token expires during its wait loop (Phase D) | S |
| 15 | Store UTC | MET | `*_utc` columns enforced by the model validator (B6); B4 | — | — |
| 15 | Display TZ configurable, default Africa/Cairo | MET (backend) | `LocalCalendar.cs:12`; setting `display.time_zone` (`Admin.cs:331-334`); B4 Cairo DST 92/100 quarter-hours; `ST:F16_…dst_days` | UI does not apply it yet (fixtures) — tracked under 24/M4 | S |
| 16 | Provider configurable | PARTIAL | `Mdms:Database:Provider` (`Infrastructure/Data/Database.cs:14-61`) | Only PG exercised this session | — |
| 16 | Full tests PG, smoke on others | PARTIAL | PG: B6, B7. SQL Server smoke exists (`database/tests/sqlserver/run-smoke.sh`); Oracle impossible | SQL Server NOT RUN this session; no CI matrix | S–M |
| 17 | HES simulator .NET service | MET | B5 40/40; PB live: `/health/ready` 200, 16,285 messages written to `hes`, 368 device events | PostgreSQL-only (decision 6 note) | — |
| 17 | Vue control page | PARTIAL | `hes-simulator/control-ui` (Advansys theme, Manrope); PB: `GET /` 200 `<title>HES Simulator</title>`, JS and CSS assets 200 | Browser rendering not verified (Playwright BLOCKED); UI build not part of `dotnet publish`; only served when the content root is the project folder | S |
| 18 | 10 defect types | MET | `Generation/DefectInjector.cs:6-38`; B5 `DefectTests.All_ten_defect_types_exist_and_parse` + one test per type | — | — |
| 18 | Device events | MET | `ST:F19_device_events_are_ingested_filtered_and_acknowledged_with_actor` | — | — |
| 18 | Late / back-fill / corrections | MET | B5 `LandingIntegrationTests.Backfill_with_defects_writes_defective_rows_and_resends` | — | — |
| 18 | Commissioning feed | PARTIAL | `HesProcessors.cs:14,44`; scenario `commission-5` | No test run this session covers it | S |
| 18 | Remote commands | MET | `ST:U08_simulated_disconnect_needs_a_second_approver_and_result_comes_back_from_hes` | — | — |
| 19 | Vue 3 + TS + Vite + Pinia + PrimeVue | MET | `frontend/package.json`; B9, B13 | — | — |
| 19 | Advansys Light theme + Manrope | PARTIAL | C1: tokens (`frontend/src/shared/theme/tokens.css`), PrimeVue Advansys preset (`theme/primevue.ts`), Manrope bundled (40 font files in `dist`, no Inter / Source Serif), "Advansys MDMS"; WCAG AA contrast unit-tested light + dark (101 checks). Control UI already Advansys | Browser rendering not verified (Playwright BLOCKED) | S |
| 20 | Apache ECharts | PARTIAL | `echarts` 5.6.0 via `shared/components/EChart.vue`: dashboard, meter and SP 360° charts, measurement editor, IMD raw payload, exception day chart | Usage and report charts (group 4) | S |
| 21 | Six locales, RTL ar/ur | PARTIAL | Shell, sign-in, Overview, Master data and Measurement data in 6 locales (non-English marked needs native review), parity PASS; `dir=rtl` for ar/ur; logical CSS alignment | Groups 4–5; RTL screenshots BLOCKED; control UI not localised | M |
| 22 | JWT built-in users | MET (backend) | `ST:Auth_login_refresh_rotation_reuse_and_lockout`; frontend sign-in wired | Frontend lacks token refresh | S |
| 22 | OIDC (Keycloak default) | PARTIAL | Backend `Api/Program.cs:58-72`; C1: frontend authorization code + PKCE (`features/auth/oidc.ts`, callback, refresh, RP logout), PKCE unit-tested | Not run against an IdP; Keycloak profile in Phase D | S–M |
| 22 | None (demo) | PARTIAL | `Hosting/Security.cs:48-73` (refused in Production) | Not run this session | S |
| 23 | Six roles + permission matrix | PARTIAL | Roles ADM/OPS/DQA/BIL/INT/AUD + PROPOSED grants (`MdmsModel.cs:1054+`), 28 permission codes; B6 privilege tests | Matrix unapproved (Q-04) | — (decision) |
| 23 | Admin-editable | PARTIAL | API `/admin/roles` CRUD; `ST:U12_custom_role_changes_effective_permissions` | UI static (`RolesView.vue`, not in nav) | S–M |
| 24 | Core MDMS (backend) | MET (backend) | `ST:U02…U07`, `ST:Vee_spike_short_gap_long_gap_wrong_unit_and_register_decrease` | — | — |
| 24 | Usage & billing determinants (backend) | MET (backend) | `ST:U09_usage_held_with_reasons_then_delivered_once_despite_outage_and_retries` | Determinant set vs prototype to confirm in Phase B | S |
| 24 | Reports & dashboards (backend) | MET (backend) | `ST:U10_reports_and_csv_export_are_unicode_and_formula_safe` | Meter inventory and interface activity reports missing | S |
| 24 | Device events & commands (backend) | MET (backend) | `ST:F19…`, `ST:U08…` | — | — |
| 24 | All of the above in the UI | PARTIAL | 12 of 19 screens on the real API after C3, incl. device events and remote commands (four-eyes enforced in UI and API) | Usage, interfaces, reports, billing delivery, administration (groups 4–5) | M |
| 25 | Billing outbox table | MET | `mdm.billing_outbox`; idempotency key; `ST:U09…` (delivered once despite outage and retries) | Contract PROPOSED (Q-06) | — |
| 25 | Mock billing REST service | MET | `backend/src/Advansys.Mdms.MockBilling/Program.cs:28-60`; exercised by `ST:U09…` | No readiness endpoint | S |
| 26 | Manual UI | MET | C2: meter / SP / account / installation screens and forms on the real API with prototype checks; live 26/26 (create, refusals, install, exchange, PII-safe edit); IT `U02`, `U03`, `U03b` | Number-format rule open (Q-20); browser rendering BLOCKED | — |
| 26 | CSV / Excel import | MET | `ST:U01_…` (incl. simulator layout); C2 Imports screen: templates, multipart upload, row error report, history; live multipart import PARTIAL with row error | — | — |
| 26 | REST API sync (IF-03) | MET | `ST:F18_rest_sync_creates_updates_rejects_and_logs_if03` | — | — |
| 26 | HES commissioning | PARTIAL | `HesProcessors.cs:44-155` | No run evidence this session | S |
| 27 | Docker Compose full stack | NOT MET | `deploy/docker-compose.yml` = `db` only; no host Dockerfiles | Phase D | M |
| 27 | Windows Server / IIS guide | NOT MET | none; no `UseWindowsService` | Phase D | M |
| 28 | GitHub Actions | NOT MET | no `.github/` | Phase D | S–M |
| 29 | Backend xUnit | PARTIAL | Domain 61/61, Integration 21/21 (C3 scenario added), Database 37/37, simulator 50/50 (incl. 10 manual-message tests) | UsageCalculator, AuditHash and mediator still have no unit tests | S–M |
| 29 | Frontend Vitest + Playwright | PARTIAL | Vitest 159/159 (10 files: theme contrast, guards, shared, dashboard, search, master data, measurement data) + control UI 1/1; Playwright **BLOCKED** (browser build missing, install awaiting approval) | E2E run; groups 4–5 tests | M |
| 29 | Logging + health checks | PARTIAL | JSON console logging + correlation id (`Api/Program.cs:19-26`); live/ready on API, Worker, HES; `ST:Health_ready_reports_database_and_openapi_is_served` | Mock billing live only; no OpenTelemetry | S |
| 30 | Markdown / diagram sources, ADRs | PARTIAL | ADR 0001–0008; generated ERD + data dictionary; C4 levels 1–2 (`docs/architecture/c4-initial.md`) | C4 levels 3–4, sequences, deployment, API reference, user guide | M |
| 30 | Word on the Advansys template | NOT MET | No `.docx` in git; prior-delivery copies only in confidential `reference/generated-docs/`; template path unconfirmed (Q-02) | Phase E | M–L |
| 31 | Configuration Reference | NOT MET | `docs/technical/configuration-reference.md` missing although cited at `backend/src/Advansys.Mdms.Api/Hosting/Security.cs:12` | Phase D | S–M |
| 32 | Technology & libraries | PARTIAL | `docs/technical/technology-inventory.md` (2026-12-10) | Stale: SqlClient/Odbc listed as planned; Oracle driver listed though declined; JwtBearer, ClosedXML, Testcontainers.MsSql, control-UI packages and fonts missing; no transitive list | S |

## Largest gaps by effort

1. **L**: Frontend parity on the real API (3/M4, 20, 21, 24-UI, 26-UI), plus backend additions listed in the
   [UI parity matrix](../frontend/ui-parity-matrix.md#backend-gaps-that-block-parity-must-be-added-in-phase-c-not-faked).
2. **M**: Advansys theme (19), Compose + IIS (27), archive job (13), VEE / usage unit tests (29), Word set (30), ZIP (1).
3. **M–L**: Sizing model and load test (12).
4. **S–M**: CI (28), Configuration Reference (31), technology inventory (32).
