# Load benchmark harness (MDMS-12)

`tools/load/Advansys.Mdms.Load` measures ingestion throughput and storage of Advansys MDMS on a disposable
PostgreSQL 16 database. It supports the estimates in
[docs/technical/sizing-model.md](../../docs/technical/sizing-model.md).

## What it measures

1. **Landing write**: bulk COPY into `hes.read_batch`, `hes.interval_read` and `hes.register_read`, one message per
   meter per day, written the same way the HES simulator writes.
2. **Ingestion and VEE**: the worker's `IngestionLoop.DrainOnceAsync`, with a configurable number of parallel loops,
   until no landing messages remain.
3. **Storage**: heap, index and total size of each partitioned table in schemas `hes` and `mdm`, row counts, landing
   statuses, measurement-day statuses and the number of VEE exceptions.
4. **Usage calculation** (added 2026-12-21): one usage request per service type for the run's days, drained by
   the worker's `UsageLoop` (`UsageSeconds`, request and transaction statuses). Billing delivery is not measured.
5. **Dashboard query** (added 2026-12-21): the real `GetDashboard(14)` handler through the in-house mediator,
   three times: the first is cold, the other two warm (`DashboardMilliseconds`).

The readings contain no defects. The harness does not call the simulator or the HTTP API.

## Safety

- The only accepted target is `--target disposable-testcontainers`. Without it, or with any other value, the
  harness exits with code 3 and does nothing.
- The harness starts its own `postgres:16-alpine` container through Testcontainers, installs the generated schema
  from `database/generated/postgresql` into it, and removes the container when it finishes.
- `--connection` and `--connection-string` are rejected. The harness cannot be pointed at an existing local
  database or at a production database.
- The default is 100 meters. More than 50,000 meters requires `--allow-large`.
- Existing containers and volumes, including `mdms-db`, are not used or changed.

## Prerequisites

- .NET SDK 10.0.300.
- Docker, running, with permission to start containers and pull `postgres:16-alpine`.
- Run from inside the repository so the generated scripts can be found.

## Usage

```bash
dotnet run --project tools/load/Advansys.Mdms.Load -- --target disposable-testcontainers
```

| Option | Default | Meaning |
|---|---|---|
| `--target disposable-testcontainers` | none | Required |
| `--meters <n>` | 100 | Number of meters, 1 to 2,000,000 |
| `--days <n>` | 1 | Consecutive local days per meter, 1 to 31 |
| `--electricity-share <0..1>` | 0.70 | Share of electricity meters (`ELEC-1P`, two 15-minute channels). The rest are water meters (`WATER`, one hourly channel) |
| `--loops <n>` | 2 | Parallel ingestion loops, 1 to 64. The worker default is 2 |
| `--end-date <yyyy-MM-dd>` | yesterday (UTC) | Last local day |
| `--allow-large` | off | Required above 50,000 meters |
| `--output <file>` | none | Write the JSON result to this file |
| `--help` | | Print usage |

Example used for the recorded results:

```bash
dotnet run --project tools/load/Advansys.Mdms.Load -- --target disposable-testcontainers --meters 2000 --days 1 --loops 2 --end-date 2026-12-19 --output tools/load/results/benchmark-2000-meters.json
```

Exit codes: 0 success, 2 invalid options, 3 refused target or unconfirmed large run.

## Results

Recorded results are in `tools/load/results/`:

- `benchmark-2000-meters.json`: 2,000 meters, 2 loops.
- `benchmark-2000-meters-4-loops.json`: 2,000 meters, 4 loops.

They are summarised in
[docs/project/evidence/load-benchmark-2026-12-20.md](../../docs/project/evidence/load-benchmark-2026-12-20.md).

Build output under `bin/` and `obj/` is ignored by git. The project is not part of `Advansys.Mdms.slnx`.
