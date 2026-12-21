# Evidence — data providers (ADR-0002 / prior ADR-014)

Date: 2026-12-13 · Host: Windows 11 Enterprise 10.0.26200, .NET SDK 10.0.300, Docker Desktop 29.10.1 (WSL2).
Everything below is what this build ran. Statuses: PASS / FAIL / BLOCKED / NOT RUN.
Licence policy: open-source only. The SQL Server Developer image is approved by the owner for disposable local
test containers only; the engine is proprietary. No Oracle driver, Oracle package or Oracle image was used.

## Summary

| Provider path | Engine (version) | Driver (version, licence) | Result |
|---|---|---|---|
| PostgreSQL native | PostgreSQL 16 (`postgres:16-alpine`, Testcontainers) | Npgsql 10.0.4 (PostgreSQL licence) | **PASS** — unchanged; 14 PostgreSQL integration tests pass |
| SQL Server native | SQL Server 2022 RTM-CU25 16.0.4255.1 Developer (`mcr.microsoft.com/mssql/server:2022-latest`, digest `sha256:e07b9699a2b7…`) | Microsoft.Data.SqlClient 7.1.2 (MIT; see SNI note) | **PASS** — 13 integration tests; dbtool init + verify (42/42) |
| ODBC → PostgreSQL | PostgreSQL 16.16 (`postgres:16-alpine`) | System.Data.Odbc 10.0.15 (MIT) + psqlODBC (LGPL) on unixODBC (LGPL), inside Docker | **PASS** on 2026-12-20: 6/6 (section 3) |
| Oracle | — | none (site-registered `Oracle.ManagedDataAccess.Client` factory) | SQL text **PASS** (unit); runtime **BLOCKED** (open-source-only policy) |

## 1. PostgreSQL native (Advansys.Data.PostgreSql) — unchanged

- `dotnet test --project database/tests/Advansys.Mdms.Database.Tests` → exit 0, **37 passed / 0 failed / 0 skipped**
  (whole project: PostgreSQL install/permission/claim/COPY tests, generation tests and the new SQL Server tests).
- `dbtool init`/`verify` without `--provider` keep the PostgreSQL behaviour (default `postgresql`).
- `dotnet run --project database/tools/Advansys.Mdms.DbTool -- check` → `OK: generated files match the model.`, exit 0.

## 2. SQL Server native (Advansys.Data.SqlServer)

Dialect: native `@name` parameters; `OFFSET … ROWS FETCH NEXT … ROWS ONLY`; `OUTPUT INSERTED.id` placed after the
column list; booleans `1`/`0`; timestamps bound as `datetime2`, dates as `date`, `SqlJson` as `nvarchar(max)`.
Claim: a `candidate` CTE (`SELECT TOP (@claim_limit) keys … WITH (READPAST) … ORDER BY …`) and
`UPDATE target … OUTPUT inserted.… FROM <table> AS target WITH (ROWLOCK, READPAST) WHERE <filter> AND EXISTS (candidate)`;
sets `status`, `picked_by`, `picked_at_utc`, `attempt_count = attempt_count + 1` like PostgreSQL.
Finding during this build: the first form tried (`TOP (n) … WITH (UPDLOCK, READPAST, ROWLOCK)` in an updatable CTE)
returned **0 rows to the second worker** — on a partitioned table the ORDER BY needs a sort, so UPDLOCK was held on
every candidate row read, not just the 12 claimed. The two-step form above fixed it (test below).
Under READ_COMMITTED_SNAPSHOT the candidate read is versioned: claims stay disjoint and non-blocking but may return
fewer rows while other claims are open (not tested; RCSI is off in the generated database).
Bulk: `SqlBulkCopy` with `CheckConstraints | KeepNulls`, joins the session transaction, 50 000-row chunks.
Scripts: split on lines consisting only of `GO`.

Integration tests (Testcontainers.MsSql 4.17.0, fresh container, database `mdms_it`, installed by `SqlServerInstaller`
with three SQL logins), `dotnet test … -- --filter-trait "Provider=SqlServer"` → exit 0, **13 passed / 0 failed**:

| Test | What it proves |
|---|---|
| Verifier_passes_every_check_on_a_fresh_install | `SqlServerVerifier` all checks pass (≥30) |
| Install_added_boundaries_for_the_whole_range | 46 boundaries = 2 daily functions × 21 days + 2 monthly × 2 months; first day boundary 2026-11-25 |
| Second_install_into_the_same_database_is_refused | refusal when `mdm.schema_version` exists |
| Logins_are_mapped_to_their_roles_only | mdms_app→mdm_app, mdms_hes→hes_writer, mdms_report→mdm_reader |
| Hes_login_cannot_read_mdm_or_delete_landing_rows | error 229 at login level |
| Reporting_login_sees_masked_personal_data_only | 229 on `mdm.account`, masked `v_account`, 229 on hes and on settings update |
| App_login_cannot_delete_measurements_change_schema_version_or_create_tables | 229 / 229 / 262 |
| Audit_log_is_append_only_and_takes_json_parameters | `SqlJson` insert + `JSON_VALUE` read back; invalid JSON → 547 (ISJSON check); UPDATE/DELETE → 229 |
| Insert_returning_id_gives_the_identity_value | `OUTPUT INSERTED.id`, ids increase |
| Offset_fetch_paging_returns_the_requested_window | rows 3..6 of 10 |
| Hes_login_bulk_copies_a_batch_into_the_right_partition | 96 rows via SqlBulkCopy in a transaction as `mdms_hes`; sum 24.0; `$PARTITION` = partition of 2026-12-01; partition row count 96 |
| Bulk_copy_enforces_check_constraints_and_rolls_back_with_the_transaction | 10 rows loaded then rolled back → 0 rows |
| Concurrent_workers_claim_disjoint_batches_with_readpast | 30 NEW rows; worker 1 claims 12 and keeps its transaction open; worker 2 claims 12 within the 10 s guard; disjoint; final states NEW 6 / worker-1 12 / worker-2 12, attempt_count 1; worker 1 took the 12 oldest |

dbtool CLI against a fresh database `mdms_cli` on a disposable container (`mdms-mssql-providers`, same image,
127.0.0.1:51434), passwords from `MDMS_*_DB_PASSWORD` (random, not recorded):

```
dbtool init --provider sqlserver --connection "Server=127.0.0.1,51434;Database=mdms_cli;User ID=sa;…" --from 2026-11-25 --to 2026-12-15
Installed model 0.2.0-m1b (scripts 2ca3399aa458), 46 partition boundaries for 2026-11-25..2026-12-15.
Logins created: mdms_app, mdms_hes, mdms_report                               exit 0
dbtool verify --provider sqlserver …   PASS: 42 checks                          exit 0
dbtool init --provider sqlserver … (again)   ERROR: The database already contains an MDMS installation …   exit 1
```

Verify checks (42): schemas; hes tables match model (8); mdm tables match model (47); 13 seed tables with model counts
(uom 6, device_config 3, config_channel 8, tou_schedule 1, tou_period 3, interface_def 5, app_setting 8,
retention_policy 10, app_role 6, app_permission 28, role_permission 74, vee_rule_set 1, vee_rule 11); schema_version;
Africa/Cairo default; retention disabled (0 enabled); grants PROPOSED; 19 privilege expectations via
`HAS_PERMS_BY_NAME` under `EXECUTE AS USER` (temporary users WITHOUT LOGIN, rolled back); probes reverted;
partitioned tables match model (10); every partitioned table has >1 partition (10 of 10).

Transactionality (observed): the installer runs scripts 01–05, the schema_version row, CREATE LOGIN / CREATE USER /
ALTER ROLE and `mdm.usp_ensure_partitions` in **one transaction** (`SET XACT_ABORT ON`) and it committed successfully —
SQL Server accepted CREATE/ALTER PARTITION FUNCTION/SCHEME, CREATE PROCEDURE/VIEW and CREATE LOGIN inside it.
A failure-injection rollback of a half-done install was **NOT RUN**. Logins are server-scoped: if a login already
exists (another MDMS database on the same server) its password is changed.

## 3. ODBC → psqlODBC → PostgreSQL 16 (Advansys.Data.Odbc)

Run on 2026-12-20 in the existing local image `mdms-odbc-tests:local`, against a disposable PostgreSQL container
`mdms-odbc-pg` on a dedicated Docker network. The container script is `shared/tests/odbc/in-container.sh`.
The run used `NuGetAudit=false` because the earlier attempt failed during restore with NU1900: the container could not
reach `https://api.nuget.org/v3/index.json` through the local proxy, and warnings are treated as errors.
The disposable database container and its network were removed by the test command after the run.

| Item | Observed |
|---|---|
| Server | PostgreSQL 16.16 on x86_64-pc-linux-musl (`postgres:16-alpine`) |
| ODBC driver | `psqlodbcw.so` (PostgreSQL Unicode), package `odbc-postgresql 1:16.00.0000-1` |
| Driver manager | unixODBC, `libodbc2 2.3.12-1ubuntu0.24.04.1` |
| Database installation | `dbtool init`: model `0.2.0-m1b`, scripts `4276edfc7027`, 58 partitions for 2026-11-25..2026-12-15; logins `mdms_app`, `mdms_hes`, `mdms_report` |
| Test command | `dotnet test --project shared/tests/Advansys.Data.Odbc.Tests` with `MDMS_ODBC_APP_CONNECTION` and `MDMS_ODBC_HES_CONNECTION` |
| Result | **PASS**: 6 passed, 0 failed, 0 skipped; exit code 0 |

Tests that passed:

| Test | What it covers |
|---|---|
| `Reports_driver_and_server` | Driver and server identification through `SQLGetInfo` |
| `Insert_returning_id_and_typed_parameters_round_trip` | Insert with returned identity and typed parameter binding |
| `Paging_with_positional_parameters_returns_the_requested_window` | Positional ODBC parameters and paging |
| `Bulk_fallback_lands_rows_in_the_right_partition_across_several_statements` | Bulk fallback into the correct partition |
| `Concurrent_workers_claim_disjoint_batches_with_skip_locked` | Concurrent status-column claims |
| `Json_parameter_lands_in_a_jsonb_column` | JSON parameter binding |

ODBC against SQL Server was **NOT RUN**.

## 4. Oracle (Advansys.Data.Oracle)

- Dialect: `:name` binds via the rewriter, `OFFSET … ROWS FETCH NEXT … ROWS ONLY`, `RETURNING id INTO :returned_id`
  (`ISqlDialect.ReturnedIdParameter`; `SqlDb.InsertReturningIdAsync` binds it as an output parameter), booleans `1`/`0`.
- Claim: PL/SQL block — `FOR UPDATE SKIP LOCKED` cursor, `FETCH … BULK COLLECT … LIMIT :claim_limit`, `FORALL` UPDATE
  of the fetched ROWIDs (status, picked_by, picked_at_utc as TIMESTAMP(3), attempt_count + 1), rows returned as an
  implicit result (`DBMS_SQL.RETURN_RESULT`, Oracle 12c+).
- Module: connections from `DbProviderFactories.GetFactory("Oracle.ManagedDataAccess.Client")`, which the deploying
  site must register; this repository ships no Oracle binary. `BindByName = true` is set by reflection. Bulk path is
  multi-row `INSERT ALL` (≤ 999 columns per statement); array binding would need the proprietary driver's types.
  Script splitting on `/` lines, trailing `;` removed from plain SQL and kept on PL/SQL.
- Unit tests (`shared/tests/Advansys.Data.Tests`, part of 40 passing tests): SQL text for paging, returning, claim,
  INSERT ALL, splitting of all generated `database/generated/oracle` scripts, missing-factory error, BindByName.
- Runtime: **BLOCKED** — the owner refused Oracle Database Free and Oracle.ManagedDataAccess.Core licences; no Oracle
  engine or driver was downloaded or run. Nothing in this section has executed against Oracle.

## 5. Build and unit tests

- `dotnet test --project shared/tests/Advansys.Data.Tests` → exit 0, **40 passed** (24 of them are the new SQL Server, ODBC and Oracle SQL-text tests).
- `dotnet test --project shared/tests/Advansys.Data.Odbc.Tests` on the host → 6 skipped (no ODBC connection strings
  on the host by design; MTP reports "Zero tests ran").
- `dotnet build Advansys.Mdms.slnx`: see section 6.

## 6. Notes and open items

- **Licence flag:** Microsoft.Data.SqlClient 7.1.2 (MIT) depends on `Microsoft.Data.SqlClient.SNI.runtime` 7.1.2, whose
  nuspec points to `LICENSE.txt` = *Microsoft Software License Terms* (redistributable native Windows networking
  library, **not open source**). On Linux SqlClient uses managed networking. Owner decision needed: accept it, or
  exclude it and force managed networking on Windows (`Switch.Microsoft.Data.SqlClient.UseManagedNetworkingOnWindows`).
- New packages: Microsoft.Data.SqlClient 7.1.2 (MIT, published 2026-11-13), System.Data.Odbc 10.0.15 (MIT,
  2026-11-10), Testcontainers.MsSql 4.17.0 (MIT, 2026-11-16, matches Testcontainers 4.17.0).
- Containers left running for inspection: `mdms-mssql-providers` (databases `mdms_dbg`, `mdms_cli`; SA password only
  in the session scratchpad). Remove with `docker rm -f mdms-mssql-providers` when no longer needed.
