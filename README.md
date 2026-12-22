# Advansys MDMS

Meter Data Management System for electricity and water, with a local HES simulator and a mock billing
service for testing.

**Status (2026-12-21):** the code for all five hosts exists, builds, and passes its automated tests.
The five hosts are the MDMS API, the worker (ingestion + VEE, HES events and commands, usage, billing delivery,
housekeeping, archive), the HES simulator with its Vue control page, mock billing, and the database layer
(55 tables in schemas `hes` + `mdm`). The Vue frontend module screens call the real API. Docker Compose starts
the database, API, worker and frontend, with the HES simulator and mock billing in the `demo` profile and Keycloak
in the `oidc` profile. GitHub Actions workflows, the release packaging scripts and Word documents on the Advansys template are in the
repository.
Against the 32 architecture decisions: 17 met, 15 partly met. The GitHub Actions run on commit `9b5d0ac` failed in
two jobs, and later changes are uncommitted.
See [docs/project/status.md](docs/project/status.md), [gap matrix](docs/project/gap-matrix.md),
[UI parity matrix](docs/frontend/ui-parity-matrix.md) and [deployment guides](docs/deployment/README.md).
Startup with the full stack: [docs/deployment/startup-guide.md](docs/deployment/startup-guide.md).

## Repository layout
| Folder | Responsibility |
|---|---|
| `backend/` | Domain, Application (CQRS, in-house mediator), Infrastructure, Api, Worker, MockBilling + tests |
| `frontend/` | Vue 3 + TypeScript + Vite + Pinia + PrimeVue web app, with mock mode for development and tests |
| `hes-simulator/` | .NET HES simulator service (writes schema `hes`) + Vue `control-ui` |
| `database/` | Logical model `database/model/MdmsModel.cs`, generators, `dbtool`, generated SQL (never hand-edit) |
| `shared/` | `Advansys.Data` plain ADO.NET dialect layer + PostgreSQL / SQL Server / Oracle / ODBC modules |
| `deploy/` | Docker Compose stack, Dockerfiles, local env generator, demo seed, Windows deployment scripts, release packaging |
| `.github/` | GitHub Actions workflows for CI and the release package |
| `docs/` | Project control, ADRs, architecture, database docs, frontend docs, publish pack |

## Prerequisites
- .NET SDK 10.0.300 (see `global.json`)
- Docker Desktop or Docker Engine with Compose v2 (for the local database and integration tests)
- Python 3 (only for `deploy/scripts/new-local-env.py`)

## Quick start (local, PostgreSQL)
```bash
dotnet build Advansys.Mdms.slnx
python deploy/scripts/new-local-env.py                                        # writes git-ignored deploy/.env
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d db   # PostgreSQL 16 on localhost:55432
database/scripts/init-local-postgres.sh                                       # or: pwsh database/scripts/init-local-postgres.ps1
```
The init script checks that generated SQL matches the model, installs it into the (empty) database in one
transaction, creates the three runtime logins from `deploy/.env`, creates partitions for the last 40 and next
14 days, and runs the `dbtool verify` checks (schemas, tables, seed data, role privileges, partitions).

## Frontend
```bash
cd frontend
npm install
npm run dev          # mock API; http://localhost:5173 — demo users ops/dqa/bil/int/aud/adm, password Aa1b92343cbf7ec464899c70d3ef2842270Zx9
npm run dev:api      # real API mode; proxies to the .NET host on http://localhost:5237
```
See [frontend/README.md](frontend/README.md). The Compose frontend serves the real API build at http://localhost:8088.

## API documentation
Run the API in Development (`dotnet run --project backend/src/Advansys.Mdms.Api`) and open <http://localhost:5237/docs>
(Scalar, Mars theme). The OpenAPI document is at `/openapi/v1.json`. Both are off outside Development unless
`ApiDocs:Enabled=true` (ADR-0007).

## Tests
```bash
dotnet test --project shared/tests/Advansys.Data.Tests
dotnet test --project backend/tests/Advansys.Mdms.Domain.Tests
dotnet test --project database/tests/Advansys.Mdms.Database.Tests   # needs Docker; starts a throwaway PostgreSQL 16
dotnet test --project backend/tests/Advansys.Mdms.Integration.Tests  # needs Docker; end-to-end scenarios on a throwaway PostgreSQL
dotnet test --project hes-simulator/tests/Advansys.HesSim.Tests
dotnet test --project shared/tests/Advansys.Data.Odbc.Tests          # skipped unless MDMS_ODBC_* is set (shared/tests/odbc/run-odbc-tests.sh)
(cd frontend && npm ci && npm run typecheck && npm run lint && npm test && npm run build)
(cd hes-simulator/control-ui && npm ci && npm run build)       # builds the control page into the simulator wwwroot
```

## Changing the database
Edit `database/model/MdmsModel.cs`, then:
```bash
dotnet run --project database/tools/Advansys.Mdms.DbTool -- generate
dotnet run --project database/tools/Advansys.Mdms.DbTool -- check
```
Commit the model and the regenerated files together. See [database/README.md](database/README.md).

## Documentation
- **Publish pack (local run evidence):** [ADV-MDMS-Local-Run-and-Publish-Pack.md](docs/ADV-MDMS-Local-Run-and-Publish-Pack.md)
- Project control: [status](docs/project/status.md) · [traceability](docs/project/requirements-traceability.md) · [open decisions](docs/project/open-decisions.md) · [sources](docs/project/source-inventory.md)
- Architecture: [ADRs](docs/adr/README.md) · [C4 (initial)](docs/architecture/c4-initial.md) · [gap matrix](docs/project/gap-matrix.md) · [UI parity](docs/frontend/ui-parity-matrix.md) · [data dictionary](docs/database/data-dictionary.md) · [ERD](docs/database/erd.md)
- [Technology inventory](docs/technical/technology-inventory.md)
