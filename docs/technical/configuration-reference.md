# Configuration reference (MDMS-31)

Status: describes the working tree of this build on 2026-12-20/21. Sources: option classes in the source code,
`appsettings*.json`, `Properties/launchSettings.json`, frontend `.env*` files, `deploy/docker-compose*.yml`,
`deploy/.env.example`, deployment scripts, test projects and the seed rows of `mdm.app_setting` and
`mdm.retention_policy` generated from `database/model/MdmsModel.cs`.

`backend/src/Advansys.Mdms.Api/Hosting/Security.cs` refers to this document for the `Mdms:Auth` settings.

Examples use placeholders. No value from the git-ignored `deploy/.env` is reproduced here.

## 1. Sources and precedence

### 1.1 .NET hosts (API, worker, mock billing, HES simulator)

The hosts use the default ASP.NET Core configuration providers. A later source overrides an earlier one:

| Order | Source | Notes |
|---|---|---|
| 1 | Defaults in the option classes | Used when no source supplies a value. |
| 2 | `appsettings.json` | Next to the application. |
| 3 | `appsettings.{Environment}.json` | Environment from `ASPNETCORE_ENVIRONMENT` (web hosts) or `DOTNET_ENVIRONMENT`. `appsettings.Development.local.json` is listed in `.gitignore` as a local file; the hosts do not add it as a configuration source. |
| 4 | User secrets | No project declares a `UserSecretsId`, so user secrets are not loaded. |
| 5 | Environment variables | `:` in a key becomes `__`, for example `Mdms__Auth__Mode`. Array entries use an index, for example `Mdms__Cors__Origins__0`. |
| 6 | Command-line arguments | For example `--Mdms:Auth:Mode=Jwt`. |

Docker Compose sets environment variables on each container, so Compose values override the JSON files in the image.
On Windows, the generated service registration script stores configuration as environment variables of the service
(`deploy/windows/new-service-scripts.ps1`). `deploy/windows/new-web-config.ps1` writes `ASPNETCORE_ENVIRONMENT`
into the generated `web.config` and states that secrets are supplied through environment variables or through
`appsettings.Production.json` protected by file permissions.

### 1.2 Runtime settings in the database

Administrators change rows of `mdm.app_setting` through `PUT /api/v1/admin/settings/{key}` (permission
`admin.settings`). `DbSettings` reads the table and caches it for 30 seconds. A value in the table overrides the
fallback coded at the call site. These settings are independent of the host configuration files.

### 1.3 Frontend build inputs

Vite reads `VITE_*` variables at build time from `.env`, `.env.local`, `.env.[mode]`, `.env.[mode].local` and from
the process environment, which has the highest priority. The production build runs `vite build --mode production`
and therefore reads `frontend/.env.production`. The development script `npm run dev` runs `vite --mode api` and
reads `frontend/.env.api`. The values are compiled into the JavaScript bundle, so changing them requires a rebuild.
`VITE_*` values are visible to every browser user and must never contain secrets (`frontend/.env.example` says so).

### 1.4 Docker Compose variables

Compose reads `deploy/.env` through `--env-file deploy/.env`. `deploy/scripts/new-local-env.py` creates that file
from `deploy/.env.example` and replaces every `CHANGE_ME` value with a random value. It refuses to overwrite an
existing file. `deploy/.env` is git-ignored.

## 2. Authentication — API, section `Mdms:Auth`

Defined in `AuthOptions` (`backend/src/Advansys.Mdms.Api/Hosting/Security.cs`). `AuthGuard.Validate` checks the
configuration at start-up and stops the API when it is unsafe.

| Setting | Type | Default | Required conditions | Precedence | Secret handling | Safe example |
|---|---|---|---|---|---|---|
| `Mdms:Auth:Mode` | string: `Jwt`, `Oidc` or `None` | `Jwt` | Any other value stops start-up. `None` is refused when the environment is `Production` and requires `AllowNoAuthDemo=true`. | Standard (§1.1). Compose: `MDMS_AUTH_MODE`. | Not secret. | `Jwt` |
| `Mdms:Auth:Issuer` | string | `advansys-mdms` | Used to issue and validate local tokens in `Jwt` mode. | Standard. Compose: `MDMS_JWT_ISSUER`. | Not secret. | `advansys-mdms` |
| `Mdms:Auth:Audience` | string | `advansys-mdms-api` | `Jwt`: required audience of local tokens. `Oidc`: accepted audience, together with `ClientId` and `AdditionalAudiences`. | Standard. Compose: `MDMS_JWT_AUDIENCE`. | Not secret. | `advansys-mdms-api` |
| `Mdms:Auth:SigningKey` | string | none | Required in `Jwt` mode; at least 32 bytes in UTF-8. HMAC-SHA256. | Standard. Compose: `MDMS_JWT_SIGNING_KEY`. | **Secret.** Supply through an environment variable or secret store. Never commit. | `<random value of at least 32 bytes>` |
| `Mdms:Auth:AccessTokenMinutes` | integer | `15` | Lifetime of local access tokens. | Standard. | Not secret. | `15` |
| `Mdms:Auth:RefreshTokenHours` | integer | `12` | Lifetime of local refresh tokens. Refresh tokens rotate; reuse of a rotated token revokes its family. | Standard. | Not secret. | `12` |
| `Mdms:Auth:Authority` | URL | none | Required in `Oidc` mode. Issuer URL of the identity provider. Published to the browser by `GET /api/v1/auth/config`. | Standard. Compose: `MDMS_OIDC_AUTHORITY`. | Not secret. | `http://host.docker.internal:8180/realms/mdms` (local Keycloak) |
| `Mdms:Auth:ClientId` | string | none | Required in `Oidc` mode. Public client id used by the browser (authorization code with PKCE, no client secret). | Standard. Compose: `MDMS_OIDC_CLIENT_ID`, default `mdms-web`. | Not secret. | `mdms-web` |
| `Mdms:Auth:Scopes` | string | `openid profile email` | Scopes requested by the browser in `Oidc` mode. | Standard. | Not secret. | `openid profile email` |
| `Mdms:Auth:RequireHttpsMetadata` | boolean | `true` | `false` is refused when the environment is `Production`. Use `false` only for a local identity provider over HTTP. | Standard. Compose: `MDMS_OIDC_REQUIRE_HTTPS`, default `true`. | Not secret. | `true` |
| `Mdms:Auth:UsernameClaim` | string, comma-separated | `preferred_username` | Claims of an OIDC token that carry the user name; the first present wins. Keycloak and Entra ID v2: `preferred_username`. Entra ID v1 and AD FS: `upn` or `unique_name`. Unknown OIDC users are created as `SSO` users without roles; an administrator assigns roles (Q-16). | Standard. | Not secret. | `preferred_username,upn,unique_name` |
| `Mdms:Auth:SubjectClaim` | string, comma-separated | `sub,oid` | Claims carrying the stable external subject stored on SSO users; the first present wins, then the name-identifier claim. Entra ID: `oid,sub`. AD FS: `sub,nameid`. | Standard. | Not secret. | `oid,sub` |
| `Mdms:Auth:MetadataAddress` | URL | none | OIDC discovery document when it is not `<Authority>/.well-known/openid-configuration`. | Standard. | Not secret. | `https://adfs.example/adfs/.well-known/openid-configuration` |
| `Mdms:Auth:ValidIssuers` | string, comma-separated | empty | Issuers accepted in addition to the one in the metadata. AD FS access tokens use `http://<host>/adfs/services/trust`. | Standard. Environment: `Mdms__Auth__ValidIssuers`. | Not secret. | `http://adfs.example/adfs/services/trust` |
| `Mdms:Auth:AdditionalAudiences` | string, comma-separated | `account` | Audiences accepted besides `Audience` and `ClientId`. Keycloak puts `account` in `aud`; set an empty value for Entra ID and AD FS. | Standard. Environment: `Mdms__Auth__AdditionalAudiences`. | Not secret. | `account` |
| `Mdms:Auth:DemoUser` | string | `demo` | `None` mode: every request runs as this user, which must exist and be active. | Standard. | Not secret. | `demo` |
| `Mdms:Auth:AllowNoAuthDemo` | boolean | `false` | Must be `true` for `None` mode. Has no effect in other modes. | Standard. Compose: `MDMS_ALLOW_NO_AUTH_DEMO`. | Not secret. | `false` |

Mode behaviour:

- **Jwt**: local users sign in with `POST /api/v1/auth/login`. Only users with `auth_source = LOCAL` are accepted.
  Five failed attempts lock the account for 15 minutes.
- **Oidc**: the API validates bearer tokens issued by `Authority`. Only users with `auth_source = SSO` are accepted. Settings per identity provider (Keycloak, Microsoft Entra ID, AD FS) and a test script for each: [identity-providers.md](../deployment/identity-providers.md).
- **None**: local demonstration only. Requests run as `DemoUser` without a token.

Resolved users and their permissions are cached for 15 seconds (`UserResolver`). Changing a user or role through the
administration endpoints clears that cache.

## 3. API host settings

| Setting | Type | Default | Required conditions | Precedence | Secret handling | Safe example |
|---|---|---|---|---|---|---|
| `ApiDocs:Enabled` | boolean | `false` (`appsettings.json`); `true` in `appsettings.Development.json` | When `true`, serves `/openapi/v1.json` and the Scalar UI at `/docs` (ADR-0007). Exposure outside Development is open decision Q-14. | Standard. Compose: `MDMS_API_DOCS_ENABLED`, default `true`. | Not secret. | `false` |
| `Mdms:Cors:Origins` | array of strings | empty (CORS disabled) | Needed only when the browser application is served from another origin. | Standard. Index syntax for environment variables. | Not secret. | `["http://localhost:5173"]` |
| `AllowedHosts` | string | `*` | ASP.NET Core host filtering. | Standard. | Not secret. | `*` |
| `Logging:LogLevel:Default` | string | `Information` | API writes JSON console logs with UTC timestamps. | Standard. | Not secret. | `Information` |
| `Logging:LogLevel:Microsoft.AspNetCore` | string | `Warning` | | Standard. | Not secret. | `Warning` |
| `ASPNETCORE_ENVIRONMENT` | string | `Production` when unset (ASP.NET Core default) | Selects `appsettings.{Environment}.json` and the Production checks of `AuthGuard`. | Environment variable; launch profiles set `Development`. Compose: `MDMS_ENVIRONMENT`, default `Development`. | Not secret. | `Development` |
| `ASPNETCORE_URLS` | string | launch profile: `http://localhost:5237` (profile `http`) or `https://localhost:7211;http://localhost:5237` (profile `https`) | Listening addresses. Compose sets `http://+:8080`. | Environment variable or `--urls`. | Not secret. | `http://localhost:5237` |
| `MDMS_ADMIN_PASSWORD` | environment variable | none | Password for `dotnet Advansys.Mdms.Api.dll create-admin <username>`. The command refuses weak passwords (at least 10 characters with upper case, lower case and a digit). | Environment only; never a command-line argument. | **Secret.** Not printed. | `<password meeting the policy>` |

Launch profiles of the API use `launchUrl: docs`.

## 4. Database — section `Mdms:Database` (API and worker)

Defined in `DatabaseOptions` (`backend/src/Advansys.Mdms.Infrastructure/Data/Database.cs`).

| Setting | Type | Default | Required conditions | Precedence | Secret handling | Safe example |
|---|---|---|---|---|---|---|
| `Mdms:Database:Provider` | string: `PostgreSql`, `SqlServer`, `Oracle`, `Odbc` (case-insensitive) | `PostgreSql` | An unknown name stops start-up. `Oracle` needs an ADO.NET provider registered by the site; the repository ships no Oracle driver. | Standard. Compose sets `PostgreSql`. | Not secret. | `PostgreSql` |
| `Mdms:Database:ConnectionString` | string | empty | Required. Empty value stops start-up with "Mdms:Database:ConnectionString is not set." Runtime login belongs to role `mdm_app` (login `mdms_app` on PostgreSQL). | Standard. Compose builds it from `MDMS_DB_NAME` and `MDMS_APP_DB_PASSWORD`. | **Secret** (contains the password). Supply through environment variables. | `Host=localhost;Port=55432;Database=mdms;Username=mdms_app;Password=<secret>` |
| `Mdms:Database:OdbcTarget` | string: `PostgreSql` or `SqlServer` | `PostgreSql` | Used only when `Provider` is `Odbc`; selects the SQL dialect. | Standard. | Not secret. | `PostgreSql` |
| `Mdms:Database:OracleProviderInvariantName` | string | `Oracle.ManagedDataAccess.Client` | Used only when `Provider` is `Oracle`; invariant name of the provider factory registered by the site. | Standard. | Not secret. | `Oracle.ManagedDataAccess.Client` |
| `Mdms:Database:CommandTimeoutSeconds` | integer | `60` | Command timeout of database commands. | Standard. | Not secret. | `60` |

Database identities (ADR-0004): the setup identity owns the schemas; runtime logins are `mdms_app` (role
`mdm_app`), `mdms_hes` (role `hes_writer`, used by the HES simulator) and `mdms_report` (role `mdm_reader`).

## 5. Worker — section `Mdms:Worker`

Defined in `WorkerOptions` (`backend/src/Advansys.Mdms.Worker/Loops.cs`). The worker also reads `Mdms:Database`.

| Setting | Type | Default | Required conditions | Precedence | Secret handling | Safe example |
|---|---|---|---|---|---|---|
| `Mdms:Worker:WorkerId` | string | `<machine name>-<process id>` | Written to claim columns and job runs. | Standard. Compose: `mdms-worker-compose`. | Not secret. | `mdms-worker-01` |
| `Mdms:Worker:PollMilliseconds` | integer | `2000` | Idle delay between polls; grows with backoff after failures. | Standard. | Not secret. | `2000` |
| `Mdms:Worker:IngestionLoops` | integer | `2` | Number of parallel ingestion loops in the process; values below 1 run one loop. | Standard. | Not secret. | `2` |
| `Mdms:Worker:BillingBaseUrl` | URL | none | Billing delivery is skipped while empty. The worker posts to `<BillingBaseUrl>/api/billing/determinants`. Contract is proposed (Q-06). | Standard. Compose: `MDMS_BILLING_BASE_URL`, default `http://mockbilling:8080`. | Not secret. | `http://localhost:5183` |
| `Mdms:Worker:BillingApiKey` | string | none | Sent as header `X-Api-Key` when set. | Standard. Compose: `MDMS_BILLING_API_KEY`. | **Secret.** | `<secret>` |
| `Mdms:Worker:BillingTimeoutSeconds` | integer | `15` | HTTP timeout of billing requests. | Standard. | Not secret. | `15` |
| `Mdms:Worker:PartitionDaysBehind` | integer | `40` | Housekeeping creates partitions from today minus this number of days. | Standard. | Not secret. | `40` |
| `Mdms:Worker:PartitionDaysAhead` | integer | `14` | Housekeeping creates partitions up to today plus this number of days. | Standard. | Not secret. | `14` |
| `Mdms:Worker:Loops` | comma-separated string | empty (all loops) | Accepted names checked by registration: `ingestion`, `events`, `usage`, `billing`, `housekeeping`, `archive`. The loop registered as `events` processes device events, commissioning notices and simulated commands. The option comment also lists `commissioning` and `commands`, but registration does not check those names separately. | Standard. | Not secret. | `ingestion,events,usage,billing,housekeeping,archive` |
| `Mdms:Worker:ArchiveDirectory` | path | `archive` under the application directory | Directory that receives JSON-lines archive files of partitions. | Standard. | Not secret; restrict file-system access to the service account. | `D:\mdms\archive` |
| `Mdms:Worker:ArchiveAllowDrop` | boolean | `false` | A partition is dropped only when this is `true`, its archive is `VERIFIED`, the file still matches its checksum and row count, the partition row count is unchanged, and the provider is PostgreSQL. Keep `false` while retention is undecided (Q-05). | Standard. | Not secret. | `false` |
| `Mdms:Worker:ArchiveIntervalSeconds` | integer | `60` | Delay between archive passes; minimum 5 seconds is applied. | Standard. | Not secret. | `60` |
| `DOTNET_ENVIRONMENT` | string | launch profile sets `Development` | Worker environment name. | Environment variable. Compose uses `ASPNETCORE_ENVIRONMENT` from `MDMS_ENVIRONMENT`. | Not secret. | `Development` |
| `ASPNETCORE_URLS` | string | not set in the launch profile | Health endpoints `/health/live` and `/health/ready`. Compose sets `http://+:8080` and publishes host port `MDMS_WORKER_PORT` (default 5238) on 127.0.0.1. | Environment variable. | Not secret. | `http://127.0.0.1:5238` |
| `Logging:LogLevel:Default`, `Logging:LogLevel:Microsoft.Hosting.Lifetime` | string | `Information` | JSON console logs. | Standard. | Not secret. | `Information` |

Fixed behaviour in worker code: billing retry delay is `min(300, 5 × 2^(attempt_count − 1))` seconds; event and
commissioning claims take up to 200 rows; usage claims take 5 requests; outbox claims take 20 rows.

## 6. Mock billing — section `MockBilling`

Test and demonstration receiver only. Contract proposed (Q-06).

| Setting | Type | Default | Required conditions | Precedence | Secret handling | Safe example |
|---|---|---|---|---|---|---|
| `MockBilling:DataDirectory` | path | `data` under the application directory | Holds `receipts.jsonl`, which records applied idempotency keys. `/health/ready` checks that the directory is writable. | Standard. Compose: `/data` on volume `mdms-mockbilling-data`. | Not secret. | `/data` |
| `MockBilling:ApiKey` | string | empty (no key check) | When set, requests under `/api` must send the same value in `X-Api-Key`; otherwise HTTP 401. | Standard. Compose: `MDMS_BILLING_API_KEY`. | **Secret.** Must equal `Mdms:Worker:BillingApiKey`. | `<secret>` |
| `ASPNETCORE_URLS` | string | launch profile: `http://localhost:5183` or `https://localhost:7058;http://localhost:5183` | Compose publishes host port `MDMS_BILLING_PORT` (default 5183). | Environment variable. | Not secret. | `http://localhost:5183` |
| `AllowedHosts` | string | `*` | | Standard. | Not secret. | `*` |

Requests to `POST /api/billing/determinants` must carry an `Idempotency-Key` header of at most 120 characters.

## 7. HES simulator — section `Simulator`

Defined in `hes-simulator/src/Advansys.HesSim.Service/Options/SimulatorOptions.cs`; values in
`hes-simulator/src/Advansys.HesSim.Service/appsettings.json`. Demonstration and test only.

| Setting | Type | Default (appsettings.json) | Required conditions | Precedence | Secret handling | Safe example |
|---|---|---|---|---|---|---|
| `Simulator:TimeZone` | IANA zone id | `Africa/Cairo` | The option comment says it must equal the MDMS `Mdms:TimeZone`. MDMS has no such configuration key; it reads `display.time_zone` from `mdm.app_setting`, whose seeded value is `Africa/Cairo`. Keep both equal. | Standard. Compose sets `Africa/Cairo`. | Not secret. | `Africa/Cairo` |
| `Simulator:ApiKey` | string | empty | When set, `/api/v1/sim/*` requires header `X-Api-Key`. | Standard. Compose: `MDMS_SIM_API_KEY`. | **Secret.** | `<secret>` |
| `Simulator:AllowInProduction` | boolean | `false` | The simulator refuses to start when the environment is `Production` unless this is `true`; it then logs a warning. | Standard. Compose sets `false`. | Not secret. | `false` |
| `Simulator:InstanceName` | string | `hessim` | Written to `picked_by` and `sim_run.started_by`. | Standard. | Not secret. | `hessim` |
| `Simulator:Database:Provider` | string: `PostgreSql` or `SqlServer` | `PostgreSql` | Selects the same `Advansys.Data` provider module as the backend (ADR-0009). Any other value stops start-up with the supported list. Tests: PostgreSQL and SQL Server (`MDMS_SIM_PROVIDER`). | Standard. | Not secret. | `PostgreSql` |
| `Simulator:Database:ConnectionString` | string | empty | Login in role `hes_writer` (login `mdms_hes`). When empty, readiness reports unhealthy and fleet synchronisation is skipped. | Standard. Compose builds it from `MDMS_DB_NAME` and `MDMS_HES_DB_PASSWORD`. | **Secret.** | `Host=localhost;Port=55432;Database=mdms;Username=mdms_hes;Password=<secret>` |
| `Simulator:Database:CommandTimeoutSeconds` | integer | `120` | | Standard. | Not secret. | `120` |
| `Simulator:Fleet:ElectricityMeters` | integer | `1400` | | Standard. Compose: `MDMS_SIM_ELECTRICITY_METERS`. | Not secret. | `1400` |
| `Simulator:Fleet:WaterMeters` | integer | `600` | | Standard. Compose: `MDMS_SIM_WATER_METERS`. | Not secret. | `600` |
| `Simulator:Fleet:Seed` | integer | `20261206` | Same seed gives the same fleet and readings. | Standard. | Not secret. | `20261206` |
| `Simulator:Fleet:FirstElectricityNumber` | integer | `100001` | First meter number, `EM100001`. | Standard. | Not secret. | `100001` |
| `Simulator:Fleet:FirstWaterNumber` | integer | `200001` | First meter number, `WM200001`. | Standard. | Not secret. | `200001` |
| `Simulator:Fleet:CommercialShare` | number 0–1 | `0.18` | Share of commercial meters. | Standard. | Not secret. | `0.18` |
| `Simulator:Fleet:ThreePhaseShare` | number 0–1 | `0.25` | Share of three-phase electricity meters (`ELEC-3P`). | Standard. | Not secret. | `0.25` |
| `Simulator:Fleet:RolloverMeters` | integer | `4` | Meters whose register passes the dial maximum. | Standard. | Not secret. | `4` |
| `Simulator:Fleet:EpochDate` | date `yyyy-MM-dd` | `2026-01-01` | Installation date of the fleet; registers are anchored at its start. | Standard. | Not secret. | `2026-01-01` |
| `Simulator:Fleet:RolloverDate` | date `yyyy-MM-dd` | `2026-12-06` | Date on which rollover meters pass the dial maximum. | Standard. | Not secret. | `2026-12-06` |
| `Simulator:Feed:AutoStart` | boolean | `false` | Starts the feed with the service. | Standard. Compose sets `false`. | Not secret. | `false` |
| `Simulator:Feed:RatePerSecond` | number | `5` | Messages per second. Changeable at run time with `PUT /api/v1/sim/settings`. | Standard; run-time change through the simulator API overrides it for the running process. | Not secret. | `5` |
| `Simulator:Feed:BatchSize` | integer | `100` | Messages per database transaction. Run-time changeable. | As above. | Not secret. | `100` |
| `Simulator:Feed:DefectPercent` | number | `10` | Share of defective messages, percent. Run-time changeable. | As above. | Not secret. | `10` |
| `Simulator:Feed:DefectTypes` | string | `all` | `all` or a comma-separated list of defect type names. Run-time changeable. | As above. | Not secret. | `all` |
| `Simulator:Feed:LatePercent` | number | `5` | Share of late messages, percent. Run-time changeable. | As above. | Not secret. | `5` |
| `Simulator:Feed:LateDelayMinutes` | integer | `20` | Delay of late messages and corrections. Run-time changeable. | As above. | Not secret. | `20` |
| `Simulator:Feed:CorrectionPercent` | number | `30` | Share of defective messages later corrected by a resend, percent. Run-time changeable. | As above. | Not secret. | `30` |
| `Simulator:Feed:Events:PerMeterPerDay` | number | `0.02` | Expected events per meter per day. | Standard. | Not secret. | `0.02` |
| `Simulator:Feed:Events:CommissionPerDay` | integer | `2` | New meters commissioned per day. | Standard. | Not secret. | `2` |
| `Simulator:Commands:PollSeconds` | integer | `5` | Polling interval for `hes.command_request`. | Standard. | Not secret. | `5` |
| `Simulator:Commands:FailurePercent` | number | `5` | Share of commands that fail, percent. | Standard. | Not secret. | `5` |
| `urls` / `ASPNETCORE_URLS` | string | `http://localhost:5080` when `urls` is empty; launch profile `http://localhost:5080` | Compose publishes host port `MDMS_SIM_PORT` (default 5080). | Standard. | Not secret. | `http://localhost:5080` |
| `ASPNETCORE_ENVIRONMENT` | string | launch profile `Development` | `Production` triggers the production guard. When the variable is unset, ASP.NET Core treats the environment as `Production`. Compose: `MDMS_SIM_ENVIRONMENT`, default `Development`. | Environment variable. | Not secret. | `Development` |

Command-line options of the simulator (`backfill`, `export-masterdata`, `export-legacy-sample`, `migrate-import`,
`migrate-reconcile`) are listed in `hes-simulator/README.md`.

## 8. Frontend build inputs (`VITE_*`)

| Variable | Type | Default | Required conditions | Precedence | Secret handling | Safe example |
|---|---|---|---|---|---|---|
| `VITE_API_MODE` | `mock` or other | `.env.example`: `mock`; `.env.api` and `.env.production`: `real`; `.env.mock`: `mock` | `resolveApiMode()` returns `mock` only when the value is `mock` (case-insensitive); any other value uses the real API. | Vite environment files by mode; process environment wins. Docker build sets `real`. | Not secret. | `real` |
| `VITE_API_BASE_URL` | URL or empty | empty | Base URL of API requests. Empty means same origin. | As above. | Not secret. | empty |
| `VITE_DEV_API_PROXY` | URL | `http://localhost:5237` | Development server proxy target for API paths. | As above. | Not secret. | `http://localhost:5237` |
| `VITE_SIM_BASE_URL` | URL or empty | `/sim` in development files; empty in `.env.production` | Empty disables the HES simulator controls in the UI. `/sim` uses the reverse proxy. | As above. Docker build argument from `MDMS_FRONTEND_SIM_BASE_URL`. | Not secret. | `/sim` |
| `VITE_DEV_SIM_PROXY` | URL | `http://localhost:5080` | Development server proxy target for `/sim`. | As above. | Not secret. | `http://localhost:5080` |
| `BASE_URL` | path | `/` | Vite built-in base path used by the router history. | Vite configuration. | Not secret. | `/` |

The Vite development server listens on port 5173.

## 9. Reverse proxy (frontend container)

| Variable | Type | Default | Required conditions | Precedence | Secret handling | Safe example |
|---|---|---|---|---|---|---|
| `MDMS_API_UPSTREAM` | `host:port` | `api:8080` | nginx forwards `/api`, `/health`, `/openapi` and `/docs` to it. Substituted at container start. | Container environment. | Not secret. | `api:8080` |
| `MDMS_SIM_UPSTREAM` | `host:port` | `hessim:8080` | nginx forwards `/sim/` to it and removes the `/sim` prefix. | Container environment. | Not secret. | `hessim:8080` |
| `MDMS_KEYCLOAK_UPSTREAM` | `host:port` | `keycloak:8080` | nginx forwards `/realms`, `/resources` and `/js` to the local Keycloak of the `oidc` profile. | Container environment. | Not secret. | `keycloak:8080` |
| `MDMS_WEB_PORT` | port number | `8088` | nginx listens on 8080 and on this published port. The OIDC issuer URL contains the published port, and the API reaches the issuer through the frontend inside Compose, so both ports must be open inside the container. When the value is 8080, `deploy/docker/frontend-listen.sh` removes the repeated listen line. Compose passes the same value used for the host port. | Container environment from `deploy/.env`. | Not secret. | `8088` |
| `NGINX_ENVSUBST_FILTER` | regular expression | `^MDMS_` | Limits which variables the nginx image substitutes. | Container environment. | Not secret. | `^MDMS_` |

## 10. Docker Compose and `deploy/.env`

| Variable | Type | Default in `deploy/.env.example` | Required conditions | Used for | Secret handling | Safe example |
|---|---|---|---|---|---|---|
| `MDMS_DB_NAME` | string | `mdms` | | `POSTGRES_DB` and connection strings. | Not secret. | `mdms` |
| `MDMS_DB_PORT` | integer | `55432` | | Host port of PostgreSQL. | Not secret. | `55432` |
| `MDMS_DB_SETUP_USER` | string | `mdms_setup` | | Setup identity that owns the schemas. | Not secret. | `mdms_setup` |
| `MDMS_DB_SETUP_PASSWORD` | string | `CHANGE_ME_setup` | Required by Compose (`:?`). | `POSTGRES_PASSWORD`, `PGPASSWORD` of db-init. | **Secret.** | `<random>` |
| `MDMS_APP_DB_PASSWORD` | string | `CHANGE_ME_app` | Required by db-init. | Login `mdms_app`; API and worker connection strings. | **Secret.** | `<random>` |
| `MDMS_HES_DB_PASSWORD` | string | `CHANGE_ME_hes` | Required by db-init. | Login `mdms_hes`; simulator connection string. | **Secret.** | `<random>` |
| `MDMS_REPORT_DB_PASSWORD` | string | `CHANGE_ME_report` | Required by db-init. | Login `mdms_report`. | **Secret.** | `<random>` |
| `COMPOSE_PROFILES` | comma list | `demo` | | Enables profile services such as `hessim`, `mockbilling`, `demo-seed`. `oidc` enables Keycloak. | Not secret. | `demo` |
| `MDMS_IMAGE_TAG` | string | `local` | | Tag of the built images `advansys-mdms/*`. | Not secret. | `local` |
| `MDMS_ENVIRONMENT` | string | `Development` | `Production` refuses demo seeding. | `ASPNETCORE_ENVIRONMENT` of API, worker and mock billing. | Not secret. | `Development` |
| `MDMS_WEB_PORT` | integer | `8088` | | Host port of the frontend, bound to 127.0.0.1. | Not secret. | `8088` |
| `MDMS_API_PORT` | integer | `5237` | | Host port of the API. | Not secret. | `5237` |
| `MDMS_WORKER_PORT` | integer | `5238` | | Host port of the worker health endpoints. | Not secret. | `5238` |
| `MDMS_SIM_PORT` | integer | `5080` | | Host port of the simulator. | Not secret. | `5080` |
| `MDMS_BILLING_PORT` | integer | `5183` | | Host port of mock billing. | Not secret. | `5183` |
| `MDMS_API_DOCS_ENABLED` | boolean | `true` | | `ApiDocs__Enabled`. | Not secret. | `true` |
| `MDMS_AUTH_MODE` | string | `Jwt` | See §2. | `Mdms__Auth__Mode`. | Not secret. | `Jwt` |
| `MDMS_JWT_ISSUER` | string | `advansys-mdms` | | `Mdms__Auth__Issuer`. | Not secret. | `advansys-mdms` |
| `MDMS_JWT_AUDIENCE` | string | `advansys-mdms-api` | | `Mdms__Auth__Audience`. | Not secret. | `advansys-mdms-api` |
| `MDMS_JWT_SIGNING_KEY` | string | `CHANGE_ME_jwt_signing_key_at_least_32_bytes` | Required in `Jwt` mode, at least 32 bytes. | `Mdms__Auth__SigningKey`. | **Secret.** | `<random value of at least 32 bytes>` |
| `MDMS_ALLOW_NO_AUTH_DEMO` | boolean | `false` | | `Mdms__Auth__AllowNoAuthDemo`. | Not secret. | `false` |
| `MDMS_BOOTSTRAP_ADMIN` | boolean | `false` | Bootstrap runs only when `true`; each run resets the administrator password. | `admin-bootstrap` service. | Not secret. | `false` |
| `MDMS_ADMIN_USER` | string | `admin` | | Administrator user name for bootstrap and demo seeding. | Not secret. | `admin` |
| `MDMS_ADMIN_PASSWORD` | string | `CHANGE_ME_Admin1` | Required when bootstrap or demo seeding runs; password policy applies. | Administrator password. | **Secret.** | `<password meeting the policy>` |
| `MDMS_SIM_ENVIRONMENT` | string | `Development` | | Simulator `ASPNETCORE_ENVIRONMENT`. | Not secret. | `Development` |
| `MDMS_SIM_ELECTRICITY_METERS` | integer | `1400` | | `Simulator__Fleet__ElectricityMeters`. | Not secret. | `1400` |
| `MDMS_SIM_WATER_METERS` | integer | `600` | | `Simulator__Fleet__WaterMeters`. | Not secret. | `600` |
| `MDMS_SIM_API_KEY` | string | empty | | `Simulator__ApiKey`; seed script header. | **Secret** when set. | empty |
| `MDMS_FRONTEND_SIM_BASE_URL` | string | `/sim` | | Build argument `VITE_SIM_BASE_URL`. | Not secret. | `/sim` |
| `MDMS_BILLING_BASE_URL` | URL | `http://mockbilling:8080` | | `Mdms__Worker__BillingBaseUrl`. | Not secret. | `http://mockbilling:8080` |
| `MDMS_BILLING_API_KEY` | string | empty | | Worker and mock billing API key. | **Secret** when set. | empty |
| `MDMS_SEED_DEMO` | boolean | `false` | Seeding runs only when `true`; refused when `MDMS_ENVIRONMENT=Production`. | `demo-seed` service. | Not secret. | `false` |
| `MDMS_SEED_DAYS` | integer | `2` | | Days of demo data. | Not secret. | `2` |
| `MDMS_SEED_METERS` | integer or empty | empty (whole fleet) | | Number of meters for demo back-fill. | Not secret. | empty |
| `MDMS_DEMO_PASSWORD` | string | `CHANGE_ME_Demo1` | Required for demo seeding. | Password of demo users `ops`, `ops2`, `dqa`, `bil`, `int`, `aud`. | **Secret.** | `<password meeting the policy>` |
| `MDMS_KEYCLOAK_PORT` | integer | `8180` | Profile `oidc`. | Host port of local Keycloak. | Not secret. | `8180` |
| `MDMS_OIDC_HOST` | host name | `host.docker.internal` | Browser and API must see the same issuer URL. | Keycloak `KC_HOSTNAME`. | Not secret. | `host.docker.internal` |
| `MDMS_KEYCLOAK_ADMIN_USER` | string | `admin` | | Keycloak bootstrap administrator. | Not secret. | `admin` |
| `MDMS_KEYCLOAK_ADMIN_PASSWORD` | string | `CHANGE_ME_keycloak_admin` | | Keycloak bootstrap administrator password. | **Secret.** | `<random>` |
| `MDMS_KEYCLOAK_DEMO_PASSWORD` | string | `CHANGE_ME_Keycloak1` | When empty, realm user passwords are not set. | Passwords of imported local Keycloak users. | **Secret.** | `<password>` |
| `MDMS_OIDC_AUTHORITY` | URL | `http://host.docker.internal:8180/realms/mdms` | Used when `MDMS_AUTH_MODE=Oidc`. | `Mdms__Auth__Authority`. | Not secret. | `http://host.docker.internal:8180/realms/mdms` |
| `MDMS_OIDC_CLIENT_ID` | string | `mdms-web` | | `Mdms__Auth__ClientId`. | Not secret. | `mdms-web` |
| `MDMS_OIDC_REQUIRE_HTTPS` | boolean | `false` | `false` allowed only outside Production. | `Mdms__Auth__RequireHttpsMetadata`. | Not secret. | `false` |
| `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` | string | from `MDMS_DB_*` | Set by Compose for the `postgres:16-alpine` image. | Database initialisation. | Password is **secret**. | |
| `PGHOST`, `PGPORT`, `PGDATABASE`, `PGUSER`, `PGPASSWORD` | string | set by Compose | | db-init connection to PostgreSQL. | Password is **secret**. | |
| `TZ`, `PGTZ` | string | `UTC` | | Container time zone. Business days use `display.time_zone`. | Not secret. | `UTC` |

`deploy/docker-compose.isolated.yml` changes the database container name to `mdms-stack-db` for a separate Compose
project. It introduces no new settings.

## 11. Windows service environment file

The generated `register-services.ps1` reads a `KEY=VALUE` file. Recognised keys listed in that script:
`MDMS_DB_HOST` (default `localhost`), `MDMS_DB_PORT` (default `5432`), `MDMS_DB_NAME` (default `mdms`),
`MDMS_APP_DB_PASSWORD`, `MDMS_HES_DB_PASSWORD`, `MDMS_JWT_SIGNING_KEY`, `MDMS_AUTH_MODE`, `MDMS_OIDC_AUTHORITY`,
`MDMS_OIDC_CLIENT_ID`, `MDMS_OIDC_REQUIRE_HTTPS`, `MDMS_BILLING_BASE_URL`, `MDMS_BILLING_API_KEY`,
`MDMS_SIM_API_KEY`, `MDMS_ENVIRONMENT` (default `Production`), `MDMS_API_URL` (default `http://127.0.0.1:5237`),
`MDMS_WORKER_URL` (default `http://127.0.0.1:5238`), `MDMS_SIM_URL` (default `http://127.0.0.1:5080`) and
`MDMS_BILLING_URL`. Values are stored as environment variables in the service registry key. Passwords and keys are
secrets. See [Windows Server and IIS deployment](../deployment/windows-server-iis.md).

Publish script parameters of `deploy/windows/publish-windows.ps1`: `OutputPath` (default `artifacts\windows`),
`FrontendMode` (`SameOrigin` default, or `SeparateSite`), `ApiProxyTarget` (default `http://localhost:5237`),
`SimulatorProxyTarget`, `SimulatorBaseUrl`, and switches `SkipFrontend`, `SkipControlUi`, `SkipDemoHosts`.

## 12. Database tool and local scripts

| Name | Type | Default | Required conditions | Secret handling | Safe example |
|---|---|---|---|---|---|
| `dbtool init --connection` | connection string | none | Required. Setup identity. | **Secret.** | `Host=localhost;Port=55432;Database=mdms;Username=mdms_setup;Password=<secret>` |
| `dbtool init/verify --provider` | `postgresql` or `sqlserver` | `postgresql` | Oracle installation is not supported by dbtool. | Not secret. | `postgresql` |
| `dbtool init --scripts` | directory | `database/generated/<provider>` | | Not secret. | `database/generated/postgresql` |
| `dbtool init --from`, `--to` | date | today − 40 days, today + 14 days | Initial partition range. | Not secret. | `2026-11-10` |
| `dbtool generate/check --root` | directory | repository root found from the current directory | | Not secret. | `.` |
| `dbtool compose-init --connection` | connection string | built from `PGHOST`, `PGPORT`, `PGDATABASE`, `PGUSER` and `PGPASSWORD` | Optional. Used by the Compose service `db-init`, whose image `deploy/docker/dbtool.Dockerfile` starts `compose-init --root /src`. PostgreSQL only; another `--provider` exits with code 2. The command runs `dbtool check`, installs the generated PostgreSQL scripts only when `mdm.schema_version` is absent, aligns the runtime login passwords, and runs `dbtool verify`. | **Secret** when supplied as a connection string. `PGPASSWORD` is **secret**. | omitted, so the connection comes from the `PG*` variables |
| `dbtool compose-init --root` | directory | repository root found from the current directory | Location of `database/generated` and `docs/database` compared by `dbtool check`. The Compose image uses `/src`. | Not secret. | `/src` |
| `PGHOST`, `PGDATABASE`, `PGUSER`, `PGPASSWORD` for `compose-init` | string | none | Required when `--connection` is omitted. A missing value stops the command with "<name> is not set." | `PGPASSWORD` is **secret**. | `PGHOST=db`, `PGDATABASE=mdms`, `PGUSER=mdms_setup` |
| `PGPORT` for `compose-init` | integer | `5432` | Used when `--connection` is omitted. A value that is not an integer falls back to `5432`. | Not secret. | `5432` |
| `MDMS_APP_DB_PASSWORD`, `MDMS_HES_DB_PASSWORD`, `MDMS_REPORT_DB_PASSWORD` for `compose-init` | environment variables | none | All three are required. If any is empty, `compose-init` exits with code 1 before changing the database. Each run sets the password of `mdms_app`, `mdms_hes` and `mdms_report` to the supplied value. | **Secret.** | `<random>` |
| `MDMS_APP_DB_PASSWORD`, `MDMS_HES_DB_PASSWORD`, `MDMS_REPORT_DB_PASSWORD` | environment variables | none | Passwords assigned to runtime logins by `dbtool init` and `deploy/docker/db-init.sh`. | **Secret.** | `<random>` |
| `MDMS_DB_NAME`, `MDMS_DB_PORT`, `MDMS_DB_SETUP_USER`, `MDMS_DB_SETUP_PASSWORD` | environment variables | from `deploy/.env` | Used by `database/scripts/init-local-postgres.sh` and `.ps1`. | Password is **secret**. | |
| `MDMS_API_URL` | URL | `http://127.0.0.1:5237` | `deploy/scripts/seed-demo.sh`. | Not secret. | `http://127.0.0.1:5237` |
| `MDMS_SIM_URL` | URL | `http://127.0.0.1:5080` | `deploy/scripts/seed-demo.sh`. | Not secret. | `http://127.0.0.1:5080` |
| `PYTHON` | path | `python3` | Interpreter used by `seed-demo.sh`. | Not secret. | `python3` |

## 13. Test variables

| Variable | Type | Default | Required conditions | Secret handling | Safe example |
|---|---|---|---|---|---|
| `MDMS_ODBC_APP_CONNECTION` | ODBC connection string | none | `shared/tests/Advansys.Data.Odbc.Tests` skips tests when unset. `shared/tests/odbc/run-odbc-tests.sh` sets it inside its container for login `mdms_app`. | **Secret.** | `Driver={PostgreSQL Unicode};Server=localhost;Port=5432;Database=mdms;Uid=mdms_app;Pwd=<secret>` |
| `MDMS_ODBC_HES_CONNECTION` | ODBC connection string | none | Same tests, login `mdms_hes`. | **Secret.** | `Driver={PostgreSQL Unicode};Server=localhost;Port=5432;Database=mdms;Uid=mdms_hes;Pwd=<secret>` |
| `MDMS_ODBC_REPORT` | file path | none | When set, the ODBC tests write driver information to this file. | Not secret. | `/out/driver.txt` |
| `MDMS_IT_PROVIDER` | `PostgreSql` or `SqlServer` | `PostgreSql` | Selects the disposable Testcontainers database of `backend/tests/Advansys.Mdms.Integration.Tests`. | Not secret. | `SqlServer` |
| `MDMS_MSSQL_SA_PASSWORD` | string | none | Required by `database/tests/sqlserver/run-smoke.sh`. The script starts SQL Server with `MSSQL_PID=Developer` (local tests only, Q-09). | **Secret.** | `<password meeting SQL Server policy>` |
| `MDMS_E2E_USER` | string | `admin` | Playwright API project `api-chromium`. | Not secret. | `admin` |
| `MDMS_E2E_PASSWORD` | string | empty | Playwright API tests are skipped when unset. | **Secret.** | `<password>` |
| `MDMS_E2E_BASE_URL` | URL | `http://127.0.0.1:5174` | Playwright project `api-chromium`. When set, the tests use this already running frontend, for example the Compose nginx service, and Playwright starts no development server. When unset, Playwright starts the Vite development server in API mode on port 5174. Read from the environment by `frontend/playwright.config.ts`. | Not secret. | `http://127.0.0.1:8088` |
| `MDMS_E2E_MEASUREMENT_DATE` | date, `yyyy-MM-dd` | `2026-12-19` | `frontend/e2e/modules.spec.ts` enters this date in the date filter of `/measurements` before it looks for a data row. The test comment says the list defaults to yesterday and the test uses the latest seeded business date. | Not secret. | `2026-12-19` |
| `PW_PROJECT` | string | unset | When set to `api`, `frontend/playwright.config.ts` starts the Vite development server in API mode, as it does when the command line names `api-chromium`. Otherwise it starts the mock-mode server on port 5173. | Not secret. | `api` |
| `PW_BROWSER_CHANNEL` | string | unset, which uses the Chromium bundled with Playwright | Selects an installed browser for the Playwright projects. The configuration comments name `chrome` and `msedge` for machines where the bundled Chromium download is unavailable. | Not secret. | `msedge` |
| `CI` | string | unset | When set, Playwright forbids tests marked as focused, retries a failed test once, and does not reuse an existing mock-mode development server. | Not secret. | `true` |

The load benchmark harness in `tools/load/` accepts command-line options only; see `tools/load/README.md`.

## 14. Runtime settings in `mdm.app_setting`

Seeded by `database/generated/postgresql/05_seed_reference.sql`. Changed with
`PUT /api/v1/admin/settings/{key}`; the value is validated against `value_type`.

| Key | Type | Seeded value | Meaning | Status |
|---|---|---|---|---|
| `display.time_zone` | STRING | `Africa/Cairo` | IANA business and display time zone; local days and reports follow it. Validated as a time-zone id. | Implementation default |
| `ingest.claim_batch_size` | INT | `100` | Landing messages a worker claims per poll. | Implementation default (A-04) |
| `ingest.stale_claim_minutes` | INT | `10` | Claims older than this are released for another worker. | Implementation default (A-04) |
| `ingest.max_attempts` | INT | `5` | Attempts after which a landing message goes to `ERROR`. | Implementation default (A-04) |
| `vee.max_estimate_gap` | INT | `4` | Informational only; the engine does not read it. Estimation limits are the `MISS` rule parameters `maxEst` and `maxInterp` of the active rule set. | Q-07 |
| `billing.max_attempts` | INT | `8` | Delivery attempts before an outbox row becomes `DEAD`. | Implementation default |
| `billing.allow_estimated` | BOOL | `true` | Whether estimated intervals may be billed. | PROPOSED (Q-06) |
| `billing.redeliver_corrections` | BOOL | `false` | `false`: once a period is delivered, a recalculated version of the same service point and period is `BLOCKED`. `true`: deliver it as a correction with its own versioned key. | PROPOSED (Q-06) |
| `command.expiry_minutes` | INT | `60` | Minutes after which an unapproved or undispatched simulated command expires. | Implementation default |

The Settings screen also looks for `demo.business_date`. It is not part of the seed data. Q-16 proposes that such an
override is allowed only in demo mode outside Production.

Precedence: the stored value is used; if the row is missing, the fallback in code applies (the same values as the
seed). Changes take effect within the 30-second cache period. None of these settings is secret. Safe example:
`ingest.claim_batch_size = 100`.

## 15. Retention policies in `mdm.retention_policy`

Ten rows are seeded, all with `is_enabled = false`, `keep_days` NULL and `archive_before_drop = true`:
`hes.read_batch` (MONTH), `hes.interval_read` (DAY), `hes.register_read` (MONTH), `mdm.imd` (MONTH),
`mdm.measurement_day` (MONTH), `mdm.interval_value` (DAY), `mdm.interval_change` (MONTH),
`mdm.register_value` (MONTH), `mdm.interface_message` (MONTH), `mdm.audit_log` (MONTH).

Administrators change them with `PUT /api/v1/admin/retention/{table}` (body: `keepDays`, `isEnabled`). A database
CHECK forbids enabling a policy without a period. Retention periods are undecided (Q-05). Dropping additionally
requires `Mdms:Worker:ArchiveAllowDrop=true`.

## 16. API reference

When `ApiDocs:Enabled` is `true`, the OpenAPI document is at `/openapi/v1.json` and the Scalar reference UI is at
`/docs`. In local development with the API launch profile this is `http://localhost:5237/docs`. The Compose
frontend proxies both paths to the API.
