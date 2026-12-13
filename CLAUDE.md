# Advansys MDMS — working notes for Claude

Greenfield Meter Data Management System (electricity + water) with a local HES simulator and mock billing.
Five milestones: M1 architecture/database → M2 simulator → M3 backend/worker/integrations → M4 frontend → M5 deployment/docs/release.

**Resume here:** [docs/project/status.md](docs/project/status.md) (current milestone, evidence, next actions) ·
[requirements-traceability.md](docs/project/requirements-traceability.md) · [open-decisions.md](docs/project/open-decisions.md) ·
[source-inventory.md](docs/project/source-inventory.md) · [docs/adr/](docs/adr/README.md)

## Non-negotiable rules
- .NET 10 LTS; Clean Architecture (Domain, Application, Infrastructure, Api) + separate Worker, MockBilling, HesSim hosts; CQRS with an in-house mediator.
- **Banned**: MediatR, AutoMapper, EF Core, Dapper, FluentAssertions v8. Data access is plain ADO.NET through `shared/src/Advansys.Data` + provider modules. Provider types never leak above Infrastructure.
- Schema = `database/model/MdmsModel.cs` → `dbtool generate`. **Never hand-edit** `database/generated/**` or `docs/database/**`; change the model and regenerate. `dbtool check` must pass.
- One database, schemas `hes` (landing) and `mdm`. Identities: setup (owner), `mdm_app`, `hes_writer`, `mdm_reader`.
- Timestamps UTC (`*_utc`); `read_date` = local business date; zone setting default `Africa/Cairo`; use `LocalCalendar` for day boundaries.
- Portable SQL: lower-case snake_case, ≤30-char identifiers, `@name` parameters, booleans via dialect, no empty-string defaults.
- Destructive retention stays disabled; never drop data before archive success is recorded.
- Unknowns (billing contract, VEE precedence, role matrix, retention, sign-off) are logged as Q-xx and implemented only as labelled, reversible proposals.
- Evidence = what this build ran. Report PASS / FAIL / BLOCKED / NOT RUN. Never reuse numbers or screenshots from `reference/`.
- `reference/` is confidential and git-ignored. No secrets in git (`deploy/.env` is ignored). No push, remote workflow, real devices or production services without approval. Don't delete data/volumes without approval.
- Commit only when the user asks.

## Commands (from repo root)
```bash
dotnet build Advansys.Mdms.slnx                                        # warnings are errors
dotnet test --project shared/tests/Advansys.Data.Tests                 # unit
dotnet test --project backend/tests/Advansys.Mdms.Domain.Tests         # unit (incl. Cairo DST)
dotnet test --project database/tests/Advansys.Mdms.Database.Tests      # generation + PostgreSQL via Testcontainers (needs Docker)
dotnet run --project database/tools/Advansys.Mdms.DbTool -- generate   # regenerate SQL + data dictionary + ERD
dotnet run --project database/tools/Advansys.Mdms.DbTool -- check      # drift gate (exit 1 on diff)
python deploy/scripts/new-local-env.py                                 # create deploy/.env with random local passwords
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d db   # PostgreSQL 16 on localhost:55432
database/scripts/init-local-postgres.sh [dbname]                       # check + init + verify (empty DB only)
```
`dotnet test` uses Microsoft.Testing.Platform (set in `global.json`); pass `--project`.
If `python` resolves to the Windows Store stub, call the real interpreter by full path.

## Layout
`shared/` Advansys.Data (+ PostgreSql) · `database/` model, tools (DbModel, DbTool), generated scripts, tests ·
`backend/` Domain, Application, Infrastructure, Api, Worker, MockBilling · `hes-simulator/` · `deploy/` · `docs/` · `tools/docs/` (reference extraction).
