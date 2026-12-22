# Advansys HES simulator (M2)

Stands in for the electricity and water head-end systems. It writes realistic readings, device events and
commissioning notices into the `hes` landing schema, executes the simulated remote commands the MDMS writes to
`hes.command_request`, injects the ten defects the MDMS must catch, and includes a simple legacy-reading migration
tool. **It is a test tool: never point it at a production database, and it never talks to real devices.**

Functional source: HES Simulator Guide (secondary, `reference/`), sections 2, 4–10. Evidence of what this build
ran: [docs/project/evidence/m2-simulator.md](../docs/project/evidence/m2-simulator.md).

```
hes-simulator/
  src/Advansys.HesSim.Service/   ASP.NET Core minimal API + hosted services + CLI (assembly "hessim")
    Generation/                  fleet, consumption model, reading generator, defect injector, events
    Data/HesStore.cs             all SQL; ADO.NET through Advansys.Data, binary COPY via BulkLoadAsync
    Services/                    feed engine, command executor, back-fill, scenarios, master data, migration
    Api/SimApi.cs                REST API under /api/v1/sim
    Cli/SimCli.cs                command line
    wwwroot/                     control page build output (generated, git-ignored)
  control-ui/                    Vue 3 + TypeScript + Vite + PrimeVue control page
  tests/Advansys.HesSim.Tests/   xunit.v3 unit + PostgreSQL (Testcontainers) integration tests
```

## Run

Prerequisites: .NET SDK 10.0.300, Node 24 / npm 11 (control page only), a database installed with
`dbtool init` and the login `mdms_hes` (role `hes_writer`).

```bash
# 1. Control page (optional; the API works without it). Output goes to src/Advansys.HesSim.Service/wwwroot.
cd hes-simulator/control-ui && npm ci && npm run build && npm test && cd ../..

# 2. A fresh database for the simulator on the Compose PostgreSQL (never drops anything)
set -a; . deploy/.env; set +a
docker exec MDMS-Database psql -U "$MDMS_DB_SETUP_USER" -d "$MDMS_DB_NAME" -c "CREATE DATABASE mdms_sim"
dotnet run --project database/tools/Advansys.Mdms.DbTool -- init \
  --connection "Host=localhost;Port=$MDMS_DB_PORT;Database=mdms_sim;Username=$MDMS_DB_SETUP_USER;Password=$MDMS_DB_SETUP_PASSWORD"

# 3. Service on http://localhost:5080 (control page at /, API at /api/v1/sim)
export ASPNETCORE_ENVIRONMENT=Development
export Simulator__Database__ConnectionString="Host=localhost;Port=$MDMS_DB_PORT;Database=mdms_sim;Username=mdms_hes;Password=$MDMS_HES_DB_PASSWORD"
dotnet run --project hes-simulator/src/Advansys.HesSim.Service --launch-profile http
```

`npm run dev` in `control-ui` serves the page on :5173 with hot reload and proxies `/api` to :5080.
The .NET host serves the built page from `wwwroot` with `UseDefaultFiles` + `UseStaticFiles`; when the page has not
been built, `/` returns a short text hint. A release/publish must run `npm ci && npm run build` before
`dotnet publish` so `wwwroot` is included (no CDN is used: fonts and icons are bundled).

At start-up the simulator inserts the fleet meters missing from `hes.meter`, takes over relay states, and re-adds meters
it commissioned in an earlier run (those present in `hes.commissioning`).

## Safety

| Guard | Behaviour |
|---|---|
| Production environment | The service **and** the CLI refuse to start (exit code 3) when the host environment is Production — this includes an unset `ASPNETCORE_ENVIRONMENT`, which ASP.NET Core treats as Production. Only `Simulator:AllowInProduction=true` overrides it, and then a warning is logged at start-up. |
| Feed | `Simulator:Feed:AutoStart` is `false`: nothing is sent until **Start feed** / `POST /start`. |
| Database identity | Use a login in role `hes_writer` (`mdms_hes`). The simulator writes only `hes.*`; it reads and updates `hes.command_request` and calls `hes.ensure_partitions` for back-dated days. |
| API key | When `Simulator:ApiKey` is set, every `/api/v1/sim/*` call needs header `X-Api-Key` (constant-time compare). Health endpoints and the static page are open; the page has an API-key field (kept in session storage). |
| Devices | Commands are executed against the simulated fleet only. |

## Settings (`Simulator` section; environment variables use `Simulator__Feed__RatePerSecond` etc.)

| Setting | Default | Description |
|---|---|---|
| `Database:Provider`, `ConnectionString`, `CommandTimeoutSeconds` | `PostgreSql`, –, `120` | Database and login in role `hes_writer`. Only PostgreSQL is implemented. |
| `TimeZone` | `Africa/Cairo` | Must equal the MDMS time zone. Local days come from `LocalCalendar` (92/96/100 quarter-hours). |
| `ApiKey` | – | When set, the API requires `X-Api-Key`. |
| `AllowInProduction` | `false` | See Safety. |
| `InstanceName` | `hessim` | Written to `command_request.picked_by`. |
| `Fleet:ElectricityMeters`, `WaterMeters` | `1400`, `600` | Fleet size. |
| `Fleet:Seed` | `20261206` | Same seed ⇒ same fleet and readings. |
| `Fleet:FirstElectricityNumber`, `FirstWaterNumber` | `100001`, `200001` | EM100001…, WM200001…. |
| `Fleet:CommercialShare`, `ThreePhaseShare` | `0.18`, `0.25` | Commercial meters; ELEC-3P share of residential electricity (commercial meters are always ELEC-3P). |
| `Fleet:RolloverMeters`, `RolloverDate` | `4`, `2026-12-06` | Meters whose register passes the dial maximum (999999.999 kWh / 99999.999 m³) during the rollover date. Half electricity, half water. |
| `Fleet:EpochDate` | `2026-01-01` | Installation date; registers are anchored at its start (`installs.csv` start_read). |
| `Feed:AutoStart` | `false` | Start feeding when the service starts. |
| `Feed:RatePerSecond`, `BatchSize` | `5`, `100` | Messages per second; messages per database transaction. |
| `Feed:DefectPercent`, `DefectTypes` | `10`, `all` | Share of defective messages; `all` or comma list of defect names. |
| `Feed:LatePercent`, `LateDelayMinutes` | `5`, `20` | Late messages (`is_late=true`), sent after the delay. |
| `Feed:CorrectionPercent` | `30` | Share of (correctable) defective messages later resent clean (`is_resend=true`, same `batch_ref`) after `LateDelayMinutes`. |
| `Feed:Events:PerMeterPerDay`, `CommissionPerDay` | `0.02`, `2` | Device events; new meters per day (spread over the local day). |
| `Commands:PollSeconds`, `FailurePercent` | `5`, `5` | Command polling; share of commands that fail with `COMM_FAILURE`. |

Feed, defect, event and command settings can be changed at run time with `PUT /settings` (not persisted).

## Landing format

Every message is one row of `hes.read_batch` (one meter, one local day) with `batch_ref` (message ID; `HS-<meter>-<yyyyMMdd>`
for the regular message, the same on a resend), `corr_id` (new GUID per delivered message), `payload_hash`
(`LandingContract.PayloadHash`), `is_late`, `is_resend`, `source_system` (`HES_SIM`, or `MIGRATION`), `channel_count`.
Values go to `hes.interval_read` (E_AI kWh + E_RI kvarh at 15 min, or W_VOL m³ at 60 min; `seq_no` from 1) and
`hes.register_read` (E_AI_REG / W_VOL_REG at the end of the local day). The register equals the previous day's
register plus the day's main-channel interval sum, wrapping at the dial maximum. All rows of one transaction are
written with binary COPY (`BulkLoadAsync`); batch ids are read back by `corr_id`.

## Defects (§5) — each can be selected on its own

| Defect (`DefectTypes` name) | What is sent | MDMS rule |
|---|---|---|
| `MissingIntervals` | All rows kept; a run of values is NULL on E_AI/E_RI or W_VOL (short 1–4 / long 16–40 quarter-hours; water 1–2 / 4–10 h) | MISS |
| `Spike` | One main-channel interval × 20–60 | SPK |
| `Negative` | One main-channel interval negative | NEG |
| `ZeroDay` | Every interval 0, register held at yesterday's value | ZERO |
| `WrongUnit` | Main channel as `Wh` / `L`, values × 1000 | UOM |
| `Duplicate` | The message twice: same `batch_ref` and rows, or a new `batch_ref` (`…-DUP`) with the same rows | duplicate detection |
| `Malformed` | Main-channel row list truncated, or channel renamed (`E_AIX`, `W_VOLX`) | CNT, DEV |
| `UnknownMeter` | Meter number `EM9xxxxx` / `WM9xxxxx` (not in the fleet or master data) | DEV |
| `RegisterDecrease` | Register below yesterday's (never on rollover meters) | REG |
| `RegisterMismatch` | Register + 10–30 % of the day's sum | SUM |

## Scenarios (§6) — `GET /scenarios`, `POST /scenarios/{name}`

`duplicate-message` (last message again with the same ID, then with a new ID; if nothing was sent yet the original is
sent first), `unknown-meter` (3), `malformed` (5, alternating truncation/rename), `spike-burst` (20 messages for
yesterday), `missing-day` (10, long gaps), `dst-days` (the DST days of the current year for 20 meters),
`rollover` (14 days, rollover date −7…+6, capped at yesterday, for the rollover meters), `power-outage` (outage +
restore for 10 electricity meters), `commission-5`. Scenario messages use `batch_ref` `SC<run>-<meter>-<yyyyMMdd>`.
Each run is a `hes.sim_run` row (`SCENARIO`).

## REST API (`/api/v1/sim`)

| Method and path | Does |
|---|---|
| `GET /status` | Counters, feed state, today/collecting date, provider, settings, back-fill progress, hes row counts |
| `POST /start`, `POST /stop` | Start or stop the feed (a `FEED` sim_run row) |
| `GET /settings`, `PUT /settings` | Read / change feed settings (partial JSON; validated) |
| `POST /backfill` | `{ "from": "2026-11-01", "to": "2026-11-30", "meters": 2000, "defectPercent": 5 }` → 202, runs in background; `to` must not be later than yesterday |
| `GET /scenarios`, `POST /scenarios/{name}` | List or run a scenario |
| `GET /fleet?offset&limit&q`, `POST /fleet/commission` | List meters; commission `{ "count": 5 }` |
| `GET /messages`, `/commands`, `/events`, `/log` | Recent activity (last 200; commands from the database) |
| `GET /dst-days/{year}` | DST days with hours, quarter-hours and hourly counts |
| `GET /masterdata` | ZIP with `accounts.csv`, `service_points.csv`, `devices.csv`, `installs.csv`; `GET /masterdata/{file}` for one file |
| `GET /health/live`, `/health/ready` | Liveness; readiness = database reachable |

Command execution: NEW commands past `expires_at_utc` → `EXPIRED`; unknown meter → `FAILED/UNKNOWN_METER`; relay
command on a water meter → `FAILED/UNSUPPORTED`; `FailurePercent` → `FAILED/COMM_FAILURE`; DISCONNECT/RECONNECT set
`hes.meter.relay_state` (+ RELAY_CHANGE event); ON_DEMAND_READ lands a register-only batch `OD-<command_ref>` for the
current local day and sets `result_batch_ref`; TIME_SYNC updates `last_contact_utc` (+ CLOCK_SYNC event).

## Command line (§9)

```text
hessim                                   run the service and control page
hessim backfill --from 2026-11-01 --to 2026-11-30 [--meters 2000] [--defects 5]
hessim export-masterdata --out masterdata
hessim export-legacy-sample --out legacy.csv [--days 30] [--meters 20] [--end 2026-10-31]
hessim migrate-import --file legacy.csv --batch B001 [--baseline baseline-B001.csv]
hessim migrate-reconcile --batch B001 [--baseline baseline-B001.csv] [--out report.csv]
```

Run with `dotnet hes-simulator/src/Advansys.HesSim.Service/bin/Debug/net10.0/hessim.dll <command> …` (or
`dotnet run --project … -- <command> …`) with the same environment/configuration as the service.
Legacy CSV: `meter_no,channel_code,uom_code,interval_start_utc,interval_minutes,value` (empty `interval_minutes` = a
register reading). `migrate-import` writes one `MIGRATION` message per meter and local day (`MIG-<batch>-<meter>-<yyyyMMdd>`)
and a baseline; `migrate-reconcile` compares the baseline with what landed in `hes` (MATCHED / MISSING / DIFFERENT_TOTAL,
exit 1 unless all match). Comparison with the MDMS measurement store (`--mdm-connection`, `mdm.migration_batch`) is
**not implemented** until M3.

## Master data export

`accounts.csv` (one per premise; synthetic names, no real personal data), `service_points.csv`, `devices.csv` and
`installs.csv` (effective from the fleet epoch, `start_read` = register at that instant) for the base fleet. Column
names follow the mdm tables with business keys. ASSUMPTION: districts `D01`–`D10` and tariffs `E-RES`, `E-COM`,
`W-RES`, `W-COM` must exist in the MDMS; the MDMS import format is defined in M3.

## Tests

```bash
dotnet test --project hes-simulator/tests/Advansys.HesSim.Tests     # unit + PostgreSQL (needs Docker)
cd hes-simulator/control-ui && npm test                              # Vitest smoke test of the control page
```
