# Load benchmark, 2026-12-20 (MDMS-12)

Result: **PASS** for two runs of 2,000 meters on disposable PostgreSQL containers. A load test with 1,000,000
meters was **NOT RUN**.

Harness: `tools/load/Advansys.Mdms.Load` ([README](../../../tools/load/README.md)).
Raw results: `tools/load/results/benchmark-2000-meters.json` and
`tools/load/results/benchmark-2000-meters-4-loops.json`.

## Environment

| Item | Value |
|---|---|
| Target | Disposable Testcontainers PostgreSQL, created for each run and removed afterwards |
| Database | PostgreSQL 16.16 on x86_64-pc-linux-musl (image `postgres:16-alpine`) |
| Operating system | Microsoft Windows 10.0.26200 |
| Runtime | .NET 10.0.8 |
| Processor | Intel Core i7-10850H, 6 cores, 12 logical processors |
| Schema | Generated scripts from `database/generated/postgresql` |

Database and benchmark process ran on the same machine. Other containers on the machine were left running or
stopped as they were; none was deleted. The existing `mdms-db` container was not used.

## Commands

```bash
dotnet run --project tools/load/Advansys.Mdms.Load -- --target disposable-testcontainers --meters 2000 --days 1 --loops 2 --end-date 2026-12-19 --output tools/load/results/benchmark-2000-meters.json
dotnet run --project tools/load/Advansys.Mdms.Load -- --target disposable-testcontainers --meters 2000 --days 1 --loops 4 --end-date 2026-12-19 --output tools/load/results/benchmark-2000-meters-4-loops.json
```

## Results

| Measure | Run 1: 2 loops | Run 2: 4 loops |
|---|---|---|
| Run at (UTC) | 2026-12-20T22:21:12Z | 2026-12-20T22:22:10Z |
| Meters | 2,000 (1,400 electricity, 600 water) | 2,000 (1,400 electricity, 600 water) |
| Local day | 2026-12-19 | 2026-12-19 |
| Setup (schema and master data), s | 5.812 | 3.799 |
| Landing messages | 2,000 | 2,000 |
| Landing interval rows | 283,200 | 283,200 |
| Landing register rows | 2,000 | 2,000 |
| Landing write, s | 3.371 | 3.512 |
| Landing write, messages/s | 593.4 | 569.5 |
| Landing write, rows/s | 84,613.7 | 81,211.1 |
| Processed messages | 2,000 | 2,000 |
| Ingestion and VEE, s | 68.780 | 32.443 |
| Ingestion and VEE, messages/s | 29.1 | 61.6 |
| Ingestion and VEE, interval rows/s | 4,117.5 | 8,729.1 |
| Landing status | `PROCESSED` 2,000 | `PROCESSED` 2,000 |
| Measurement days | `FINAL` 5,400 | `FINAL` 5,400 |
| VEE exceptions | 0 | 0 |
| `mdm.interval_value` rows | 283,200 | 283,200 |
| `mdm.measurement_day` rows | 5,400 | 5,400 |
| `mdm.register_value` rows | 2,000 | 2,000 |
| `mdm.imd` rows | 5,400 | 5,400 |
| `mdm.interval_change` rows | 0 | 0 |
| Database size, bytes | 81,427,479 | 80,804,887 |

### Table sizes, run 1

| Table | Heap bytes | Index bytes | Total bytes | Partitions |
|---|---|---|---|---|
| `hes.interval_read` | 23,199,744 | 12,165,120 | 35,397,632 | 4 |
| `hes.read_batch` | 819,200 | 540,672 | 1,400,832 | 1 |
| `hes.register_read` | 172,032 | 98,304 | 303,104 | 1 |
| `mdm.audit_log` | 0 | 32,768 | 40,960 | 1 |
| `mdm.imd` | 1,392,640 | 581,632 | 2,015,232 | 1 |
| `mdm.interface_message` | 434,176 | 442,368 | 917,504 | 1 |
| `mdm.interval_change` | 0 | 16,384 | 24,576 | 1 |
| `mdm.interval_value` | 14,811,136 | 10,362,880 | 25,239,552 | 4 |
| `mdm.measurement_day` | 802,816 | 434,176 | 1,269,760 | 1 |
| `mdm.register_value` | 172,032 | 98,304 | 303,104 | 1 |

### Table sizes, run 2

| Table | Heap bytes | Index bytes | Total bytes | Partitions |
|---|---|---|---|---|
| `hes.interval_read` | 23,199,744 | 12,165,120 | 35,389,440 | 4 |
| `hes.read_batch` | 1,007,616 | 548,864 | 1,589,248 | 1 |
| `hes.register_read` | 180,224 | 98,304 | 303,104 | 1 |
| `mdm.audit_log` | 0 | 32,768 | 40,960 | 1 |
| `mdm.imd` | 1,417,216 | 565,248 | 2,015,232 | 1 |
| `mdm.interface_message` | 458,752 | 385,024 | 876,544 | 1 |
| `mdm.interval_change` | 0 | 16,384 | 24,576 | 1 |
| `mdm.interval_value` | 14,811,136 | 9,838,592 | 24,698,880 | 4 |
| `mdm.measurement_day` | 802,816 | 417,792 | 1,245,184 | 1 |
| `mdm.register_value` | 188,416 | 106,496 | 319,488 | 1 |

Partition counts include partitions created ahead of the loaded day that contain no rows.

## SHA-256 of result files

| File | SHA-256 |
|---|---|
| `tools/load/results/benchmark-2000-meters.json` | `FF4AF399720FA417F8E5E042EC6B69227F5E0265F8C5F5596E6CD97B092A6DF9` |
| `tools/load/results/benchmark-2000-meters-4-loops.json` | `33711AA528620BDED2423E5460D57381A87BECF7FF5F5901555317522CF7AC60` |

## Limits

- 2,000 meters and one day. Extrapolation to 1,000,000 meters is in
  [sizing-model.md](../../technical/sizing-model.md) and is an estimate.
- No defective readings, corrections or exceptions.
- No concurrent API users.
- PostgreSQL only. SQL Server and Oracle were not measured.
- Electricity meters used configuration `ELEC-1P`.
- Each configuration was run once, so run-to-run variation was not measured.
