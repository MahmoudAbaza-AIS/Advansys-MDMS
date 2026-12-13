# Database

| Path | Content |
|---|---|
| `model/MdmsModel.cs` | **The** logical model (single source). PARTIAL: 27 of ~52 tables. |
| `tools/Advansys.Mdms.DbModel` | Model DSL, validator, generators (PostgreSQL, SQL Server, Oracle ×2, docs). |
| `tools/Advansys.Mdms.DbTool` | CLI: `generate`, `check`, `init`, `verify`. |
| `generated/<provider>/` | Generated scripts `01_schemas_and_roles` … `05_seed_reference` + `SHA256SUMS`. Do not edit. |
| `scripts/` | Local initialisation scripts (PostgreSQL). |
| `tests/` | Generation tests and PostgreSQL integration tests (Testcontainers). |

## Script order
1. `01_schemas_and_roles.sql` — schemas `hes`, `mdm`; roles `mdm_app`, `hes_writer`, `mdm_reader` (SQL Server: partition functions/schemes)
2. `02_tables.sql` — tables, keys, CHECKs, foreign keys, indexes, comments
3. `03_partitions.sql` — partition maintenance (PostgreSQL: `hes.ensure_partitions`, `mdm.ensure_partitions`, `mdm.v_partition`)
4. `04_security.sql` — grants and masked reporting views
5. `05_seed_reference.sql` — idempotent reference data (units, configurations, settings, retention registry, roles, permissions, PROPOSED grants)

## Provider status
| Provider | Generated | Executed | Notes |
|---|---|---|---|
| PostgreSQL 16 | yes | **PASS** (fresh installs + 35 checks + integration tests) | `dbtool init/verify` |
| SQL Server 2022 | yes | **PASS** (smoke, 45 checks, `tests/sqlserver/run-smoke.sh`) | Installed with `sqlcmd`; no `dbtool` installer and no C# provider module yet. 2019 and 2025 NOT RUN |
| Oracle 19c+, Partitioning option | yes | NOT RUN | Partitioning is a separately licensed EE option (Q-09) |
| Oracle 19c+, no partitioning | yes | NOT RUN | |

Generating a script is not evidence that it runs on that provider.

## Installing (PostgreSQL)
```bash
dotnet run --project database/tools/Advansys.Mdms.DbTool -- init --connection "Host=...;Database=...;Username=<setup>;Password=..." [--from 2026-11-01 --to 2026-12-31]
dotnet run --project database/tools/Advansys.Mdms.DbTool -- verify --connection "..."
```
Runtime logins are created only when `MDMS_APP_DB_PASSWORD`, `MDMS_HES_DB_PASSWORD`, `MDMS_REPORT_DB_PASSWORD`
are set. The setup identity needs CREATEROLE to create logins. `init` refuses a database that already has
`mdm.schema_version` (upgrades are not supported yet).
