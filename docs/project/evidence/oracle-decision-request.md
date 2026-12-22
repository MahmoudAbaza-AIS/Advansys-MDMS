# Oracle provider: decision request (Q-09)

Prepared 2026-12-21 for the owner. Decisions affected: **7** (ADR-014 data access with evidence per provider),
**13** (partitioning, including the Oracle variants) and **16** (configurable providers, smoke tests on the others).
Status of all three: **PARTIAL, BLOCKED (Q-09)**. No Oracle result in this build is reported as PASS.

## Why it is blocked

- Decision 4 requires free and open-source dependencies. The owner declined Oracle's free driver
  (`Oracle.ManagedDataAccess.Core`, proprietary licence) earlier in the project.
- No open-source ADO.NET driver for Oracle with production use is known to this build. The ODBC route
  (`System.Data.Odbc`, MIT) still needs Oracle's ODBC driver or Instant Client, which are also proprietary.
- So no Oracle runtime test can run without either an exception to decision 4 or a driver the customer supplies.

## What exists and what was checked

| Item | Where | Check | Result |
|---|---|---|---|
| Generated Oracle scripts, with and without the Partitioning option | `database/generated/oracle`, `database/generated/oracle-nopartitioning` | `GenerationTests.All_four_provider_variants_are_generated`, `Committed_generated_files_match_the_model`, `No_generated_identifier_exceeds_30_characters`, `Oracle_nonpartitioned_variant_has_no_partition_clause_and_partitioned_variant_does`, `Script_set_rejects_hand_edited_scripts` (`database/tests/Advansys.Mdms.Database.Tests`) | PASS in the generation tests (no Oracle server) |
| Oracle dialect and module | `shared/src/Advansys.Data.Oracle` (`OracleDialect`, `OracleModule` with a site-registered `DbProviderFactory`, no package reference) | `ProviderDialectTests.Oracle_rewrites_to_colon_binds_with_offset_fetch_paging`, `Oracle_insert_returns_the_id_through_an_output_bind`, `Oracle_claim_locks_with_skip_locked_then_updates_and_returns_an_implicit_result`, `Oracle_splits_on_slash_lines_and_strips_semicolons_from_plain_sql_only`, `Oracle_generated_scripts_split_into_driver_ready_batches`, `Oracle_bulk_uses_insert_all_within_the_column_limit`, `Oracle_module_needs_a_site_registered_provider_factory`, `Oracle_module_turns_on_bind_by_name_and_maps_types_without_provider_types` (`shared/tests/Advansys.Data.Tests`) | PASS in the unit tests (SQL text only) |
| Installing the scripts on an Oracle server | — | — | **NOT RUN** (no driver, no server) |
| Application integration scenarios on Oracle | — | — | **NOT RUN** |

These tests check SQL **text**: structure, batch splitting, identifier length, binds and the generated statement
shapes. No Oracle parser or server has run the scripts. They are not runtime evidence.

## Options

| Option | What it means | Licence consequence | Work needed | Effect on decisions 7, 13, 16 |
|---|---|---|---|---|
| **A. Site-supplied driver** | The customer installs an Oracle ADO.NET driver under its own Oracle licence and registers it as the `Oracle` provider factory. MDMS ships no Oracle binary. The code path already exists (`OracleModule` with a site factory). | MDMS stays free and open source (decision 4 holds). The customer's Oracle licence covers the driver and the database. | Oracle runtime tests run only where the driver is present: a site or test environment with Oracle Database (for example Oracle Database Free) and the driver, run by the customer or by Advansys under the customer's licence. Add a `MDMS_IT_PROVIDER=Oracle` fixture and a smoke suite that is skipped, **with a reported reason**, where the driver is absent. | Can reach MET once the Oracle suite passes in such an environment and the evidence is recorded. |
| **B. Named exception to decision 4** | Approve a specific non-open-source driver, for example `Oracle.ManagedDataAccess.Core`, as an exception, and reference it from `Advansys.Data.Oracle`. | Decision 4 gains a recorded exception. The driver's licence terms apply to everyone who receives the build. The licence check lists it under "not open source, approved exception". | Add the package; add an Oracle Testcontainers fixture (image `gvenzl/oracle-free` or Oracle's own image, both under Oracle terms); run the database and integration suites in CI. | Can reach MET after the suites pass in CI. |
| **C. Remove Oracle from decisions 7 and 16** | Record Oracle as a future item. Keep the generated scripts and dialect as unsupported code, or remove them. | None. | Update decisions 7, 13 and 16, the traceability, the publish document and the configuration reference. | Decisions 7, 13 and 16 are re-scored without Oracle. They can reach MET on PostgreSQL, SQL Server and ODBC evidence alone. |

## Recommendation

Option **A** keeps decision 4 intact and matches how the code is already built (a site-registered factory). It still
needs one Oracle test environment before the three decisions can be scored MET. If the customer has no Oracle
requirement, option **C** is the cheapest honest result.

## Answer

| Option chosen (A / B / C) | Name | Date | Notes |
|---|---|---|---|
| | | | |
