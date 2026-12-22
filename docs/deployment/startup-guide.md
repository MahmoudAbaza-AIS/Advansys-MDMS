# Advansys MDMS startup guide

This guide explains how to start a release of Advansys MDMS with Docker Compose or as local processes, how to initialize the database, how to create the first users, and how to verify the services through their health endpoints.

Publish mode of the .NET applications in the container images and in the Windows publish output: **framework-dependent**.

## 1. Prerequisites

| Tool | Version | Needed for |
|---|---|---|
| Docker Engine or Docker Desktop with Compose v2 | Compose 2.20 or later | Compose startup, database and integration tests |
| .NET SDK | 10.0.300 (see `global.json`) | Local process startup, build, tests, `dbtool` |
| Node.js and npm | Node.js 22 | Frontend and simulator control page |
| Python | 3.x | `deploy/scripts/new-local-env.py`, demo seed script |
| PowerShell | 5.1 or 7 | Windows scripts. Commands below use `powershell`, which is Windows PowerShell 5.1; `pwsh` works the same way when PowerShell 7 is installed |
| PostgreSQL | 16 | Database, when not using the Compose database |

If `python` opens the Microsoft Store, call the interpreter by its full path or use `py -3`.

## 2. Configuration file

```bash
python deploy/scripts/new-local-env.py
```

This creates `deploy/.env` from `deploy/.env.example` with random local passwords. The file is git-ignored. Never commit it or copy it into a delivery archive.

Important variables:

| Variable | Purpose |
|---|---|
| `MDMS_DB_SETUP_PASSWORD` | Password of the setup identity that installs the schema |
| `MDMS_APP_DB_PASSWORD`, `MDMS_HES_DB_PASSWORD`, `MDMS_REPORT_DB_PASSWORD` | Passwords of runtime logins `mdms_app`, `mdms_hes`, `mdms_report` |
| `MDMS_JWT_SIGNING_KEY` | Signing key for local JWT sign-in, at least 32 bytes |
| `MDMS_BOOTSTRAP_ADMIN`, `MDMS_ADMIN_USER`, `MDMS_ADMIN_PASSWORD` | First administrator. Created only when `MDMS_BOOTSTRAP_ADMIN=true` |
| `COMPOSE_PROFILES=demo` | Starts the simulator and mock billing with the default Compose command |
| `MDMS_SEED_DEMO` | Synthetic demo data. Default `false`; refused when `MDMS_ENVIRONMENT=Production` |
| `MDMS_WEB_PORT`, `MDMS_API_PORT`, `MDMS_WORKER_PORT`, `MDMS_SIM_PORT`, `MDMS_BILLING_PORT`, `MDMS_DB_PORT` | Host ports |

An existing `deploy/.env` created before these variables were added still starts the database. Add `MDMS_JWT_SIGNING_KEY` and the administrator settings before starting the API.

## 3. Start with Docker Compose

Database only, as used during development:

```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d db
```

Full stack:

```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d --build
```

With `COMPOSE_PROFILES=demo` in `deploy/.env`, this starts the database, database initialization, API, administrator bootstrap, worker, web application, HES simulator, mock billing and the optional demo seed job. Without that setting, add the demo services explicitly:

```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env --profile demo up -d --build
```

Local OIDC testing with Keycloak:

```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env --profile oidc up -d
```

Set `MDMS_AUTH_MODE=Oidc` before starting the API to use Keycloak. The realm `mdms` contains the public client `mdms-web`, which uses the authorization code flow with PKCE (S256) and redirects to `/auth/callback`. The issuer is `http://mdms.localhost:8088/realms/mdms` by default. The web application's nginx forwards `/realms`, `/resources` and `/js` to Keycloak, and inside Compose `mdms.localhost` is an alias of the frontend, so the browser and the API use the same issuer. Open the web application at http://mdms.localhost:8088 for OIDC sign-in, because the redirect URI uses that origin. Keycloak is for local testing only.

Default addresses on the local machine:

| Service | Address |
|---|---|
| Web application | http://localhost:8088 |
| API | http://localhost:5237 (`/health/live`, `/health/ready`, `/docs` in Development) |
| Worker health | http://localhost:5238/health/ready |
| HES simulator and control page | http://localhost:5080 |
| Mock billing | http://localhost:5183 |
| PostgreSQL | localhost:55432 |
| Keycloak | http://127.0.0.1:8180 directly; through the web application at http://mdms.localhost:8088/realms/mdms |

### Compose project and existing database

The Compose project is named `advansys-mdms`. Every container has a readable name:

| Service | Container | Runs |
|---|---|---|
| frontend | `MDMS-Web-App` | always |
| api | `MDMS-API` | always |
| worker | `MDMS-Worker` | always |
| db | `MDMS-Database` | always |
| hessim | `MDMS-HES-Simulator` | profile `demo` |
| mockbilling | `MDMS-Mock-Billing` | profile `demo` |
| keycloak | `MDMS-Keycloak` | profile `oidc` |
| db-init, admin-bootstrap, demo-seed, keycloak-init | `MDMS-Database-Init`, `MDMS-Admin-Bootstrap`, `MDMS-Demo-Seed`, `MDMS-Keycloak-Init` | once, then exit |

`MDMS_CONTAINER_PREFIX` (default `MDMS`) changes the prefix. Docker names cannot contain spaces, so the words are joined with hyphens. The database data is in the volume `advansys-mdms_mdms-db-data`. A database container created by an older version under the name `mdms-db` is recreated as `MDMS-Database` on the next `up`; the data stays in the volume.

To run a separate copy without using the existing container or volume:

```bash
docker compose -p advansys-mdms-stack -f deploy/docker-compose.yml -f deploy/docker-compose.isolated.yml --env-file deploy/.env up -d --build
```

Give the copy free host ports in its environment file, for example `MDMS_DB_PORT=55433`. If the default copy is running at the same time, also give it another container prefix, for example `MDMS_CONTAINER_PREFIX=MDMS-Stack`.

Stop the stack without deleting data:

```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env --profile demo --profile oidc down
```

`down` keeps named volumes. Adding `-v` deletes them, including the database; do that only with approval.

## 4. Database initialization

In Compose, the `db-init` service runs automatically:

1. `dbtool check` confirms that the generated scripts match the model.
2. If the database is empty, `dbtool init` installs `database/generated/postgresql` and creates the runtime logins from `deploy/.env`.
3. If `mdm.schema_version` already exists, installation is skipped.
4. The passwords of `mdms_app`, `mdms_hes` and `mdms_report` are set from `deploy/.env`.
5. `dbtool verify` checks the installation.

View its result:

```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env logs db-init
```

For local processes, start the database and initialize it from the source tree:

```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d db
database/scripts/init-local-postgres.sh
# Windows: powershell -ExecutionPolicy Bypass -File database/scripts/init-local-postgres.ps1
```

This script expects an empty database. If the database is already installed, run only verification:

```bash
dotnet run --project database/tools/Advansys.Mdms.DbTool -- verify --connection "Host=localhost;Port=55432;Database=mdms;Username=mdms_setup;Password=<setup password>"
```

## 5. Start as local processes

Load the values from `deploy/.env` into the shell, then start each host in its own terminal.

API, PowerShell:

```powershell
Get-Content deploy\.env | Where-Object { $_ -match '^[A-Z_]+=' } | ForEach-Object { $k, $v = $_ -split '=', 2; Set-Item "Env:$k" $v }
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'http://localhost:5237'
$env:Mdms__Database__Provider = 'PostgreSql'
$env:Mdms__Database__ConnectionString = "Host=localhost;Port=$env:MDMS_DB_PORT;Database=$env:MDMS_DB_NAME;Username=mdms_app;Password='$env:MDMS_APP_DB_PASSWORD'"
$env:Mdms__Auth__Mode = 'Jwt'
$env:Mdms__Auth__SigningKey = $env:MDMS_JWT_SIGNING_KEY
dotnet run --project backend/src/Advansys.Mdms.Api
```

Worker, with the same database settings:

```powershell
$env:ASPNETCORE_URLS = 'http://localhost:5238'
$env:Mdms__Worker__BillingBaseUrl = 'http://localhost:5183'
dotnet run --project backend/src/Advansys.Mdms.Worker
```

Mock billing and simulator (demo):

```powershell
$env:ASPNETCORE_URLS = 'http://localhost:5183'
dotnet run --project backend/src/Advansys.Mdms.MockBilling
```

```powershell
cd hes-simulator\control-ui; npm ci; npm run build; cd ..\..
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'http://localhost:5080'
$env:Simulator__Database__ConnectionString = "Host=localhost;Port=$env:MDMS_DB_PORT;Database=$env:MDMS_DB_NAME;Username=mdms_hes;Password='$env:MDMS_HES_DB_PASSWORD'"
dotnet run --project hes-simulator/src/Advansys.HesSim.Service
```

Web application:

```powershell
cd frontend
npm ci
npm run dev:api
```

Open http://localhost:5173. The development server forwards `/api` to the API and `/sim` to the simulator.

Windows Server deployment with IIS and Windows services is described in [windows-server-iis.md](windows-server-iis.md).

## 6. Administrator and demo users

Create the first administrator.

Compose: set `MDMS_BOOTSTRAP_ADMIN=true` and `MDMS_ADMIN_PASSWORD` in `deploy/.env`, then run:

```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up admin-bootstrap
```

Set `MDMS_BOOTSTRAP_ADMIN=false` afterwards. Each bootstrap run resets the administrator password to `MDMS_ADMIN_PASSWORD`.

Local process:

```powershell
$env:MDMS_ADMIN_PASSWORD = '<password>'
$env:Mdms__Database__ConnectionString = "Host=localhost;Port=55432;Database=mdms;Username=mdms_app;Password='<mdms_app password>'"
dotnet run --project backend/src/Advansys.Mdms.Api -- create-admin admin
```

The password needs at least 10 characters with upper case, lower case and a digit.

Demo users and synthetic data are optional and belong to demo and test environments:

```bash
MDMS_ADMIN_PASSWORD=... MDMS_DEMO_PASSWORD=... deploy/scripts/seed-demo.sh 2
```

The script creates demo users `ops`, `ops2`, `dqa`, `bil`, `int` and `aud`, imports the simulator fleet and back-fills readings. In Compose, set `MDMS_SEED_DEMO=true` with the demo profile to run the same script as the `demo-seed` job. Demo seeding is refused when `MDMS_ENVIRONMENT=Production`.

Sign in to the web application with `admin` or a demo user.

## 7. Verify

```bash
curl -fsS http://localhost:8088/healthz
curl -fsS http://localhost:8088/health/ready
curl -fsS http://localhost:5237/health/live
curl -fsS http://localhost:5237/health/ready
curl -fsS http://localhost:5238/health/ready
curl -fsS http://localhost:5080/health/ready
curl -fsS http://localhost:5183/health/live
docker compose -f deploy/docker-compose.yml --env-file deploy/.env --profile demo ps
```

Expected results: each health request returns HTTP 200; `/health/live` returns `Healthy`; long-running containers report `healthy`; `db-init` and `admin-bootstrap` exit with code 0.

Open http://localhost:8088 and sign in. Open http://localhost:5080 for the simulator control page.

Check container health from Compose:

```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env ps -a
```

## 8. Build and test from source

```bash
dotnet build Advansys.Mdms.slnx
dotnet test --project shared/tests/Advansys.Data.Tests
dotnet test --project backend/tests/Advansys.Mdms.Domain.Tests
dotnet test --project hes-simulator/tests/Advansys.HesSim.Tests
dotnet test --project database/tests/Advansys.Mdms.Database.Tests
dotnet test --project backend/tests/Advansys.Mdms.Integration.Tests
dotnet run --project database/tools/Advansys.Mdms.DbTool -- check
cd frontend && npm ci && npm run typecheck && npm run lint && npm test && npm run locale:parity && npm run build
cd ../hes-simulator/control-ui && npm ci && npm run build
```

The database and integration tests start disposable PostgreSQL containers and need Docker.

## 9. Release archive

Create a versioned archive:

```powershell
powershell -ExecutionPolicy Bypass -File deploy/scripts/package-release.ps1 -OutputDirectory artifacts
```

```bash
deploy/scripts/package-release.sh artifacts
```

The archive is named `Advansys-MDMS-<version>-<gitsha>.zip`. It contains the source, deployment assets, documentation, `RELEASE-MANIFEST.json`, `SHA256SUMS`, and `STARTUP-GUIDE.md`. It excludes secrets, `deploy/.env`, local databases, build output, `node_modules`, caches, test results, `.git`, and the confidential `reference/` folder.

Verify an archive by extracting it into a clean directory and checking checksums and excluded files:

```powershell
powershell -ExecutionPolicy Bypass -File deploy/scripts/verify-release.ps1 -Archive artifacts\Advansys-MDMS-<version>-<gitsha>.zip
powershell -ExecutionPolicy Bypass -File deploy/scripts/verify-release.ps1 -Archive artifacts\Advansys-MDMS-<version>-<gitsha>.zip -BuildAndTest
```

`-BuildAndTest` also runs the build and unit tests listed in section 8 that do not need Docker, plus the frontend checks.
