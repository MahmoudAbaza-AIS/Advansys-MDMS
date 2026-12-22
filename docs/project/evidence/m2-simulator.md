# M2 HES simulator — evidence

Date: 2026-12-13. Environment: Windows 11 Enterprise 10.0.26200, .NET SDK 10.0.300, Node 24.13.0 / npm 11.6.2,
Docker 29.10.1 (Docker Desktop, WSL2), PostgreSQL 16 (`postgres:16-alpine`: Testcontainers and Compose `mdms-db`).
Only what this build ran is listed. Model version installed: `0.2.0-m1b`.

## Build and tests

| # | Check | Command | Exit | Result | Evidence |
|---|---|---|---|---|---|
| 1 | Solution build (warnings as errors) | `dotnet build Advansys.Mdms.slnx` | 0 | **PASS** | 0 warnings, 0 errors. One earlier attempt the same session exited 1 with 3 errors that were not captured and did not reproduce on the immediate rebuild (other engineers were editing backend/shared concurrently); simulator projects alone built clean before and after. |
| 2 | Simulator tests (unit + PostgreSQL integration) | `dotnet test --project hes-simulator/tests/Advansys.HesSim.Tests` | 0 | **PASS** | 40 / 40 (32 unit, 8 integration on a fresh Testcontainers PostgreSQL 16 installed by `PostgreSqlInstaller`, simulator connected as `mdms_hes`). First runs: 3 then 1 failure — wrong test expectations (fleet proportion 13/7 not 14/6, shared-DB filters) and one product fix (fleet sync re-added every `hes.meter` row; now only meters in `hes.commissioning`). |
| 3 | Control page install | `npm ci` (hes-simulator/control-ui) | 0 | **PASS** | 196 packages from the committed `package-lock.json` (resolved with `--before=2026-11-29`) |
| 4 | Control page build | `npm run build` (`vue-tsc --noEmit` + `vite build`) | 0 | **PASS** | output in `src/Advansys.HesSim.Service/wwwroot` (index.html, JS 817 kB / 180 kB gzip, CSS, bundled Manrope + PrimeIcons fonts; no CDN) |
| 5 | Control page smoke test | `npm test` (Vitest 3.2.4, jsdom) | 0 | **PASS** | 1 / 1: tiles, provider, scenarios and DST days rendered from the API; Start feed issues `POST api/v1/sim/start`. First run failed: jsdom lacks `ResizeObserver` (test stub added). |

Unit tests cover: default fleet (2,000 meters, EM100001…EM101400, WM200001…WM200600, ELEC-1P/ELEC-3P/WATER, 4 rollover
meters, ~18 % commercial), same seed ⇒ same fleet/readings/hash, different seed ⇒ different hash, DST days
(2026-04-24 → 92 quarter-hours / 23 hourly, 2026-10-29 → 100 / 25, 2026-12-01 → 96 / 24), register = previous +
interval sum, rollover on the rollover date, payload hash (contract, order-independent, fixed vector), each of the ten
defects individually (+ variants), defect share and corrections, master-data files, Production refusal (service and CLI)
and explicit override. Integration tests cover: back-fill rows through the hes login (counts, stored hash = recomputed
hash, `sim_run`), DST day 2026-10-29 outside the install range (partitions created via `hes.ensure_partitions`, 100
quarter-hours), defects + resends, command executor (EXECUTED DISCONNECT/ON_DEMAND_READ/TIME_SYNC, FAILED UNSUPPORTED /
UNKNOWN_METER / COMM_FAILURE, EXPIRED; commands inserted as `mdms_app`), all nine scenarios, feed with late messages
and no resend after restart, migration import + reconcile.

## Run against the Compose database

Database `mdms_sim` created next to the existing ones (`mdms`, `mdms_r2`, `mdms_r3` untouched, nothing dropped).

| # | Check | Command | Exit | Result | Evidence |
|---|---|---|---|---|---|
| 6 | Create database | `docker exec mdms-db psql -U <setup> -d mdms -c "CREATE DATABASE mdms_sim"` | 0 | **PASS** | `CREATE DATABASE` |
| 7 | Install schema | `dbtool init --connection <setup on mdms_sim> --from 2026-11-01 --to 2026-12-27` (passwords from `deploy/.env`) | 0 | **PASS** | model 0.2.0-m1b, 130 partitions, logins mdms_app, mdms_hes, mdms_report (existing logins re-set to the same `.env` passwords) |
| 8 | Verify schema | `dbtool verify --connection <setup on mdms_sim>` | 0 | **PASS** | 40 checks |
| 9 | Start service | `dotnet hessim.dll` (Development, login `mdms_hes`, port 5080) | — | **PASS** | `/health/live` 200, `/health/ready` 200 "Healthy", `/` 200 (control page), status: 2,000 meters, feed stopped (AutoStart false); start-up inserted 2,000 rows in `hes.meter` |
| 10 | Feed start/stop | `PUT /settings {"ratePerSecond":50}` 200; `POST /start` 200; 12 s; `POST /stop` 200 | — | **PASS** | collecting 2026-12-12, 2,000 planned; 598 sent (50 defective, 3 duplicates, 11 events, 1 meter commissioned) |
| 11 | Late messages | `PUT /settings {"latePercent":50,"lateDelayMinutes":0,"ratePerSecond":20}`; start 6 s; stop | — | **PASS** | 59 `is_late` batches for 2026-12-12; 748 `HS-` batches for that day |
| 12 | All nine scenarios | `POST /scenarios/{name}` | — | **PASS** | all 200: duplicate-message 2 msgs, unknown-meter 3, malformed 5, spike-burst 20, missing-day 10, dst-days 40, rollover 56 (4 meters), power-outage 20 events, commission-5 5 meters; unknown name → 404 |
| 13 | Back-fill 2 days × 20 meters | `POST /backfill {"from":"2026-12-10","to":"2026-12-11","meters":20,"defectPercent":5}` | — | **PASS** | 202; run 11 done 40/40 meter-days, 41 messages (1 duplicate) in 0.25 s; future `to` → 400 |
| 14 | Commission 5 | `POST /fleet/commission {"count":5}` | — | **PASS** | 200, EM101405, WM200603…WM200606 |
| 15 | DST days, master data, activity | `GET /dst-days/2026`, `GET /masterdata`, `GET /messages|events|log|fleet` | — | **PASS** | 2026-04-24 23 h / 92, 2026-10-29 25 h / 100; ZIP 74,735 bytes: accounts 1,400, service_points 2,000, devices 2,000, installs 2,000 rows; fleet total 2,011 |
| 16 | Commands (inserted as `mdms_app`, executed by the running service) | `psql -U mdms_app … INSERT INTO hes.command_request …` then query as `mdms_hes` | 0 | **PASS** | EVD-CMD-1 DISCONNECT EXECUTED; -2 RECONNECT EXECUTED (relay back to CONNECTED); -3 DISCONNECT on water FAILED/UNSUPPORTED; -4 ON_DEMAND_READ EXECUTED, result_batch_ref OD-EVD-CMD-4; -5 TIME_SYNC EXECUTED; -6 expired → EXPIRED |
| 17 | CLI back-fill | `hessim backfill --from 2026-11-25 --to 2026-11-26 --meters 2000 --defects 5` | 0 | **PASS** | run 13: 4,079 messages (229 defective, 61 corrections), 576,924 intervals, 4,079 registers, 91 events in 12.22 s (334 msg/s) |
| 18 | CLI export-masterdata | `hessim export-masterdata --out <scratch>` | 0 | **PASS** | four files, 2,000 meters |
| 19 | CLI export-legacy-sample | `hessim export-legacy-sample --out legacy.csv --days 7 --meters 10 --end 2026-11-20` | 0 | **PASS** | 9,982 rows |
| 20 | CLI migrate-import | `hessim migrate-import --file legacy.csv --batch E001` | 0 | **PASS** | 70 MIGRATION messages, baseline 119 rows |
| 21 | CLI migrate-reconcile | `hessim migrate-reconcile --batch E001 --mdm-connection x` | 0 | **PASS** (landing only) | 119 / 119 MATCHED; prints that MDMS-side comparison is not implemented yet |
| 22 | Production refusal | `ASPNETCORE_ENVIRONMENT=Production hessim.dll`; and with no environment set, `hessim export-masterdata` | 3 / 3 | **PASS** | "REFUSED: … refuses to start in the Production environment …" |
| 23 | Production override + API key | `ASPNETCORE_ENVIRONMENT=Production Simulator__AllowInProduction=true Simulator__ApiKey=… hessim.dll --urls :5083` (no DB) | — | **PASS** | warning logged; `/api/v1/sim/status` no key 401, wrong key 401, right key 200; `/health/live` 200; `/health/ready` 503 (no database) |

hes row counts in `mdms_sim` after the run (queried as `mdms_hes`; before the late-message check #11):

| table | rows |
|---|---|
| hes.meter | 2,011 |
| hes.read_batch | 4,945 (HES_SIM 4,875, of which 62 resends; MIGRATION 70; distinct corr_id = rows; payload_hash never null) |
| hes.interval_read | 698,693 |
| hes.register_read | 4,945 |
| hes.device_event | 126 |
| hes.commissioning | 11 (device_config_code always filled) |
| hes.command_request | 6 |
| hes.sim_run | 14 (FEED 1, SCENARIO 9, BACKFILL 2, COMMISSION 1, MIGRATION 1; all stopped) |

E_AI intervals per batch on DST days in `mdms_sim`: 2026-04-24 = 92, 2026-10-29 = 100.

## Not run

| Check | Status | Why |
|---|---|---|
| MDMS processing of the landed data (VEE outcomes in §5/§6 "expected in the MDMS") | **NOT RUN** | MDMS worker is M3 |
| Other providers (SQL Server, Oracle, ODBC) | **NOT RUN** | simulator implements PostgreSQL only |
| Control page in a real browser (visual check) | **NOT RUN** on 2026-12-13 | only the Vitest/jsdom smoke test and HTTP 200 for `/`. On 2026-12-21 the control page was opened in Chrome and the `commission-5` scenario was run from it: **PASS**, see [follow-up-2026-12-21.md](follow-up-2026-12-21.md#4-simulator-control-page-in-a-browser-mdms-17) |
| Load at default fleet over 14 days (guide §11) | **NOT RUN** | 2-day / 2,000-meter CLI back-fill only (334 msg/s) |
