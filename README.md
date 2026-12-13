# Advansys MDMS

Meter Data Management System for electricity and water, with a local HES simulator and a mock billing
service for testing. **Status: milestone 1 in progress** — the database model (partial), SQL generation,
PostgreSQL installation and the PostgreSQL data layer work; the API, worker, simulator, mock billing and
web application are not built yet. See [docs/project/status.md](docs/project/status.md).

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
14 days, and runs 35 verification checks (schemas, tables, seed data, role privileges, partitions).

## Frontend (M4a — mock UI)
```bash
cd frontend
npm install
npm run dev          # mock API; http://localhost:5173 — demo users ops/dqa/bil/int/aud/adm, password Password1!
```
See [frontend/README.md](frontend/README.md) and [docs/frontend/implementation-status.md](docs/frontend/implementation-status.md).
Real API mode (`npm run dev:api`) proxies to the .NET host; business endpoints are not implemented yet.

## API documentation
Run the API in Development (`dotnet run --project backend/src/Advansys.Mdms.Api`) and open <http://localhost:5237/docs>
(Scalar, Mars theme). The OpenAPI document is at `/openapi/v1.json`. Both are off outside Development unless
`ApiDocs:Enabled=true` (ADR-0007).

## Tests
```bash
dotnet test --project shared/tests/Advansys.Data.Tests
dotnet test --project backend/tests/Advansys.Mdms.Domain.Tests
dotnet test --project database/tests/Advansys.Mdms.Database.Tests   # needs Docker; starts a throwaway PostgreSQL 16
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
- Architecture: [ADRs](docs/adr/README.md) · [C4 (initial)](docs/architecture/c4-initial.md) · [data dictionary](docs/database/data-dictionary.md) · [ERD](docs/database/erd.md)
- [Technology inventory](docs/technical/technology-inventory.md)
