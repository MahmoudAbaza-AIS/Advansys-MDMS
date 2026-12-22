# Sizing model for 1,000,000+ meters (MDMS-12)

Status: **design estimate**. This model combines the channel definitions in this build with storage and throughput
measured on a disposable PostgreSQL database for 2,000 meters. **No load test with 1,000,000 meters was run.**
Figures for one million meters are linear extrapolations and are labelled as estimates.

Measured results: [Load benchmark, 2026-12-20](../project/evidence/load-benchmark-2026-12-20.md).
Harness: [tools/load/README.md](../../tools/load/README.md).

Units: 1 GB = 10^9 bytes; 1 TB = 10^12 bytes.

## 0. Target (owner decision pending)

Proposed form of the decision-12 target, added 2026-12-21:

> For **1,000,000 meters** (70 % electricity with two 15-minute channels, 30 % water with one hourly channel), the
> previous local day (D-1) is landed, validated (VEE), stored and turned into usage transactions within **N hours**
> of the last reading arriving, on hardware **H**, with the dashboard answering in under **2 seconds** during the run.

| Parameter | Proposal | Status |
|---|---|---|
| N (hours for D-1 ingestion, VEE and usage) | 6 | **Owner decision**: not given in the brief |
| H (database and worker hardware) | One database server, 16 cores, 64 GB RAM, NVMe storage; workers on separate hosts | **Owner decision**: not given |
| Dashboard response | 2 s at the 95th percentile during the run | Proposal |

Until N and H are decided, the measurements in section 5 are compared with the arrival windows in 5.1, and no
pass or fail is stated for 1,000,000 meters.

## 1. Assumptions

Every row marked **Assumption** is a choice made for this estimate. It is not an agreed requirement.

| # | Item | Value used | Basis |
|---|---|---|---|
| S-1 | Meter count | 1,000,000 | Requested sizing target |
| S-2 | Channel mix | 70 % electricity, 30 % water (700,000 and 300,000 meters) | **Assumption.** Same share as the HES simulator default fleet (1,400 electricity, 600 water) |
| S-3 | Electricity interval channels | `E_AI` and `E_RI`, 15 minutes: 2 × 96 = 192 interval rows per meter per 24-hour day | Seeded configurations `ELEC-1P` and `ELEC-3P`. Channel codes are placeholders (Q-03) |
| S-4 | Water interval channel | `W_VOL`, 60 minutes: 24 interval rows per meter per 24-hour day | Seeded configuration `WATER` |
| S-5 | Register channels | One register reading per meter per day: `E_AI_REG` or `W_VOL_REG` | Seeded configurations |
| S-6 | Messages | One landing message per meter per day | **Assumption.** Matches the benchmark and the simulator's daily message per meter |
| S-7 | Day length | 24 hours for annual totals | In `Africa/Cairo`, daylight-saving days have 23 or 25 hours: electricity 15-minute channels then have 92 or 100 intervals, water hourly channels 23 or 25. Over a year the extra and missing hours cancel |
| S-8 | Peak arrival window | All readings of one day arrive within 4 hours | **Assumption.** The arrival pattern of a production head-end is unknown. Section 5 shows other windows |
| S-9 | Defects, corrections, late messages | None in the storage baseline | **Assumption.** Corrections create new versions and change history in `mdm.interval_change`; exceptions add rows to `mdm.vee_exception`. Add an allowance for them (section 4) |
| S-10 | Retention | Undecided (Q-05). All ten retention policies are seeded disabled with no period | Scenarios of 90, 365 and 730 days in section 4 are **illustrative assumptions only** |
| S-11 | Compression | None | PostgreSQL tables in the benchmark were uncompressed heap tables |
| S-12 | Database | PostgreSQL 16 with the generated partitioning | Default provider. SQL Server and Oracle storage was not measured |

## 2. Rows per day

| Quantity | Per meter per day | 1,000,000 meters per day (estimate) |
|---|---|---|
| Electricity interval rows | 192 | 700,000 × 192 = 134,400,000 |
| Water interval rows | 24 | 300,000 × 24 = 7,200,000 |
| **Interval rows, total** | 141.6 average | **141,600,000** |
| Register rows | 1 | 1,000,000 |
| Landing messages (`hes.read_batch`) | 1 | 1,000,000 |
| Channel-days (IMD rows and `mdm.measurement_day` rows, interval and register channels) | electricity 3, water 2; average 2.7 | 2,700,000 |

Interval rows are stored twice: in the landing table `hes.interval_read` and, after validation, in
`mdm.interval_value`.

For 2,000,000 meters, double every figure in this section.

## 3. Measured storage per row

From benchmark run 1 (2,000 meters, one day, 283,200 interval rows, PostgreSQL 16.16). Sizes include all
partitions of the table and their indexes. `Total` also includes auxiliary storage such as free-space maps.

| Table | Rows | Heap bytes | Index bytes | Total bytes | Total bytes per row | Index share of total |
|---|---|---|---|---|---|---|
| `hes.interval_read` | 283,200 | 23,199,744 | 12,165,120 | 35,397,632 | 125.0 | 34.4 % |
| `mdm.interval_value` | 283,200 | 14,811,136 | 10,362,880 | 25,239,552 | 89.1 | 41.1 % |

Index overhead relative to heap: 52.4 % for `hes.interval_read` and 70.0 % for `mdm.interval_value`.

Run 2, with 4 ingestion loops, measured 125.0 bytes per row for `hes.interval_read` and 87.2 bytes per row for
`mdm.interval_value`.

Other high-volume tables in run 1, for 2,000 messages and 5,400 channel-days:

| Table | Total bytes | Per |
|---|---|---|
| `hes.read_batch` | 1,400,832 | 700 bytes per message |
| `hes.register_read` | 303,104 | 152 bytes per register row |
| `mdm.imd` | 2,015,232 | 373 bytes per channel-day |
| `mdm.interface_message` | 917,504 | 459 bytes per message |
| `mdm.measurement_day` | 1,269,760 | 235 bytes per channel-day (interval and register channels) |
| `mdm.register_value` | 303,104 | 152 bytes per register row |
| **Sum** | **6,209,536** | 3,105 bytes per meter |

These smaller tables contain empty partitions created ahead by installation and fixed per-partition overhead, so
their bytes per row are upper bounds for larger volumes.

Whole database size in run 1: 81,427,479 bytes, including master data, reference data and system catalogues.

## 4. Storage estimate for 1,000,000 meters

Linear scaling of run 1 by a factor of 500 (1,000,000 / 2,000). **Estimate.**

| Component | Per day | 90 days | 365 days | 730 days |
|---|---|---|---|---|
| `hes.interval_read` (landing, with indexes) | 17.70 GB | 1.59 TB | 6.46 TB | 12.92 TB |
| of which indexes | 6.08 GB | 0.55 TB | 2.22 TB | 4.44 TB |
| `mdm.interval_value` (validated, with indexes) | 12.62 GB | 1.14 TB | 4.61 TB | 9.21 TB |
| of which indexes | 5.18 GB | 0.47 TB | 1.89 TB | 3.78 TB |
| Other high-volume tables (messages, registers, IMD, interface log, measurement days) | 3.10 GB | 0.28 TB | 1.13 TB | 2.27 TB |
| **Total, high-volume tables** | **33.42 GB** | **3.01 TB** | **12.20 TB** | **24.40 TB** |

The periods of 90, 365 and 730 days are illustrative assumptions. Retention is undecided (Q-05), and while every
policy is disabled storage grows without limit.

Not included in the total:

- Write-ahead log, backups and replicas. Size depends on the database configuration.
- Archive files written before a partition is dropped. A JSON-lines archive stores the same rows as text and is
  stored outside the database; its size was not measured.
- Corrections, change history (`mdm.interval_change`), exceptions, usage transactions, billing outbox and audit
  log. **Assumption:** add 10–20 % to the total for these until they are measured with defects enabled.
- Master data. It grows with the number of meters and changes, and is small compared with interval data.

If landing data in `hes.interval_read` were kept for a shorter period than validated data, landing storage would
fall in proportion. No such policy is decided.

## 5. Throughput

### 5.1 Required rate by arrival window (assumption S-8)

| Arrival window for one day's readings | Messages per second | Interval rows per second |
|---|---|---|
| 1 hour | 277.8 | 39,333 |
| 2 hours | 138.9 | 19,667 |
| 4 hours | 69.4 | 9,833 |
| 6 hours | 46.3 | 6,556 |
| 8 hours | 34.7 | 4,917 |
| 24 hours | 11.6 | 1,639 |

### 5.2 Measured rate (2,000 meters, one development machine)

| Stage | 2 ingestion loops | 4 ingestion loops |
|---|---|---|
| Landing write with bulk COPY, interval and register rows per second | 84,613.7 | 81,211.1 |
| Ingestion and VEE, messages per second | 29.1 | 61.6 |
| Ingestion and VEE, interval rows per second | 4,117.5 | 8,729.1 |

Machine: Intel Core i7-10850H, 6 cores, 12 logical processors; PostgreSQL 16.16 in a Docker container on the same
machine. The readings contained no defects and produced no exceptions.

### 5.2a Staged runs, Phase F (2026-12-21)

Same machine and harness, one simulated day, 4 ingestion loops, PostgreSQL 16.16 in a disposable container with
default memory settings (`shared_buffers` 128 MB; Docker VM 7.6 GB RAM). Raw results:
`tools/load/results/phase-f-2000-meters.json`, `phase-f-20000-meters.json`.

| Measure | 2,000 meters | 20,000 meters | 100,000 meters |
|---|---|---|---|
| Landing rows written | 285,200 | 2,852,000 | — |
| Landing write, rows/s | 135,111 | 48,674 | — |
| Ingestion and VEE, messages/s | 67.3 | 35.2 | about 21 (partial, see below) |
| Usage calculation, s (service points/s) | 49.8 (40) | 741.5 (27) | NOT RUN |
| Dashboard query, ms (cold, warm, warm) | 141, 81, 59 | 1,662, 348, 196 | NOT RUN |
| Database size per meter-day | 41.5 kB | 37.7 kB | — |
| `mdm.interval_value` heap / index | 14.8 MB / 9.8 MB | 147.8 MB / 140.7 MB | — |

The 100,000-meter run was **stopped** by the session host because the machine ran low on memory, after about
14,000 of 100,000 messages had been processed (roughly 21 messages/s). No result file was written.

Observations (measured, two complete points only):
- Throughput per message **falls as the data grows** (67 → 35 → about 21 messages/s). Scaling is not linear on
  this host; the database working set outgrows the default buffers. A straight-line extrapolation from these runs
  would overstate capacity, so none is given.
- Usage calculation is slower than ingestion and also falls with size. The worker processes each usage request in
  **one transaction, one service point after another, on one thread** (`UsageLoop`). At 1,000,000 meters that is one
  very long transaction per service type. Proposal: split requests into batches of service points, commit per batch,
  and run usage loops in parallel; then measure again.
- The interval index grows as fast as the table (index/heap 0.66 → 0.95), consistent with random-order inserts into
  the primary-key B-tree.

A 1,000,000-meter day needs roughly 38–42 GB for one day of data alone and more memory than this host has:
**BLOCKED on hardware** (target hardware H is an owner decision, section 0).

### 5.3 Comparison

- Landing writes were far faster than processing. Processing by ingestion and VEE is the limiting stage.
- With 4 loops, measured processing was 61.6 messages per second, below the 69.4 messages per second needed for a
  4-hour window, and above the 46.3 needed for a 6-hour window.
- Linear extrapolation, **not a measurement**: processing 1,000,000 messages would take about 9.5 hours with
  2 loops and about 4.5 hours with 4 loops at the measured rates.
- Doubling the loops from 2 to 4 roughly doubled throughput in these two runs. Scaling beyond 4 loops was not
  measured and cannot be assumed to stay linear, because loops share one database.
- Defects, exceptions, corrections and concurrent user queries were absent from the benchmark and would reduce
  throughput.

Capacity for 1,000,000 meters on production hardware is **not established**. It needs a benchmark on the target
hardware with the expected defect rate and concurrent workload.

## 6. Partitioning

From ADR-0005 and the generated schema:

| Table | Partition key | Grain |
|---|---|---|
| `hes.interval_read` | `read_date` | Day |
| `mdm.interval_value` | `interval_start_utc` | Day (UTC) |
| `hes.read_batch`, `hes.register_read`, `mdm.imd`, `mdm.measurement_day`, `mdm.interval_change`, `mdm.register_value` | `read_date` | Month |
| `mdm.interface_message` | `created_at_utc` | Month |
| `mdm.audit_log` | `occurred_at_utc` | Month |

- PostgreSQL uses declarative range partitions. There is no default partition, so a row without a partition fails.
- The worker housekeeping loop creates partitions from `PartitionDaysBehind` (40) days before today to
  `PartitionDaysAhead` (14) days after today.
- At 1,000,000 meters, one daily partition of `mdm.interval_value` holds about 141.6 million rows and about
  12.6 GB including indexes (estimate). One daily partition of `hes.interval_read` holds about 17.7 GB.
- Daily partitions let retention remove old data by dropping a partition after its archive is verified.
- SQL Server uses partition functions and schemes. Oracle has a partitioned script set, which needs the
  Partitioning option, and a non-partitioned set. The Oracle choice is undecided (Q-09).

## 7. Worker parallelism

| Setting | Default | Effect |
|---|---|---|
| `Mdms:Worker:IngestionLoops` | 2 | Parallel ingestion loops in one worker process. Values below 1 run one loop |
| `ingest.claim_batch_size` (`mdm.app_setting`) | 100 | Landing messages claimed per poll by one loop |
| `ingest.stale_claim_minutes` | 10 | Claims older than this return to `NEW` |
| `Mdms:Worker:Loops` | all | Selects which loops run, so ingestion can run in separate worker processes |

Claims use row locking that skips rows locked by another loop (`SKIP LOCKED` on PostgreSQL, `READPAST` on SQL
Server), so several loops and several worker processes can claim different messages. Options for more throughput,
to be confirmed by measurement:

1. Increase `Mdms:Worker:IngestionLoops`.
2. Run additional worker processes with `Mdms:Worker:Loops=ingestion`.
3. Size database CPU, memory and storage I/O for concurrent ingestion, VEE history queries and index maintenance.

## 8. How to refine this model

1. Run the harness with more meters and several days, on hardware similar to the target:
   `dotnet run --project tools/load/Advansys.Mdms.Load -- --target disposable-testcontainers --meters 20000 --days 3 --loops 4`.
2. Repeat with different loop counts to find where throughput stops growing.
3. Add defective readings and corrections once the harness supports them.
4. Measure SQL Server if that provider is selected.
5. Replace assumptions S-2, S-6, S-8 and S-10 when the owner decides the channel mix, arrival pattern and
   retention (Q-05).
