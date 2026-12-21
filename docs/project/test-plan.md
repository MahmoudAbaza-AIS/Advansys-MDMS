# Test plan

This plan covers the test projects in this build. The results are in the evidence files under
`docs/project/evidence/`, and each file states its own date. Results from earlier dates describe the build at that
time. SRS v0.3 is missing (Q-01), so acceptance criteria from the SRS cannot be confirmed.

## 1. Scope

The tests cover:
- the data layer and database providers;
- the generated database schema;
- domain rules: VEE, usage and the calendar;
- backend scenarios through the API and worker;
- the HES simulator;
- the web application and the simulator control page;
- ingestion throughput.

## 2. Test suites

| Suite | Type | Coverage |
|---|---|---|
| `shared/tests/Advansys.Data.Tests` | Unit | Provider dialects, row mapping, SQL parameter rewriting; SQL text for SQL Server, ODBC and Oracle |
| `shared/tests/Advansys.Data.Odbc.Tests` | Integration (ODBC) | ODBC access to PostgreSQL as `mdms_app` and `mdms_hes`; skipped unless `MDMS_ODBC_*_CONNECTION` is set (`shared/tests/odbc/run-odbc-tests.sh`) |
| `backend/tests/Advansys.Mdms.Domain.Tests` | Unit | Audit hash chain, local calendar including Cairo daylight saving, in-house mediator, usage calculator, VEE engine |
| `backend/tests/Advansys.Mdms.Integration.Tests` | Integration | End-to-end scenarios, archive and parity tests on disposable Testcontainers databases; provider from `MDMS_IT_PROVIDER` (`PostgreSql` by default, or `SqlServer`) |
| `database/tests/Advansys.Mdms.Database.Tests` | Generation and integration | Generated SQL matches the model; PostgreSQL installation; SQL Server installation and data |
| `hes-simulator/tests/Advansys.HesSim.Tests` | Unit and integration | Defect injection, reading generation, host, landing writes to PostgreSQL, manual messages |
| `frontend` (Vitest) | Unit | Administration, usage, locale placeholders and parity, measurements, master data, shared utilities, search, dashboard, router guards, theme contrast, date formatting, capabilities |
| `frontend/e2e` (Playwright) | Browser | `smoke.spec.ts` and `mock-rtl.spec.ts` (mock mode); `overview.spec.ts` and `modules.spec.ts` (real API, needs `MDMS_E2E_PASSWORD`); `oidc.spec.ts` (Keycloak, `MDMS_E2E_OIDC=true`) |
| `hes-simulator/control-ui` (Vitest) | Unit | Control page rendering and feed start |
| `tools/load/Advansys.Mdms.Load` | Load benchmark | Ingestion throughput and storage on a disposable PostgreSQL container |

## 3. Commands

```
dotnet build Advansys.Mdms.slnx
dotnet test --project shared/tests/Advansys.Data.Tests
dotnet test --project shared/tests/Advansys.Data.Odbc.Tests
dotnet test --project backend/tests/Advansys.Mdms.Domain.Tests
dotnet test --project backend/tests/Advansys.Mdms.Integration.Tests
dotnet test --project database/tests/Advansys.Mdms.Database.Tests
dotnet test --project hes-simulator/tests/Advansys.HesSim.Tests
dotnet run --project database/tools/Advansys.Mdms.DbTool -- check
cd frontend && npm ci && npm run typecheck && npm run lint && npm test && npm run locale:parity && npm run build
cd hes-simulator/control-ui && npm ci && npm test && npm run build
dotnet run --project tools/load/Advansys.Mdms.Load -- --target disposable-testcontainers
```

Database and integration tests start disposable containers and need Docker. `dotnet test` uses
Microsoft.Testing.Platform and takes `--project`.

## 4. Result states

A result is PASS, FAIL, BLOCKED or NOT RUN. Only checks that this build ran are reported as PASS.

## 5. Environments

- PostgreSQL 16 (`postgres:16-alpine`), the default provider.
- SQL Server 2022 Developer edition, for local tests only (Q-09).
- Oracle: runtime tests are blocked; the edition and Partitioning option are undecided (Q-09).
- ODBC: psqlODBC to PostgreSQL in the ODBC test image; certified pairs are open (Q-13).
