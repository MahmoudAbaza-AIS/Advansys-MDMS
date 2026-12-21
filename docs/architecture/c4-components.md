# C4 model — level 3: components (MDMS-30)

Status: describes the working tree of this build on 2026-12-21. Levels 1 and 2 are in
[c4-initial.md](c4-initial.md). Level 4 is in [c4-code.md](c4-code.md).

The containers follow level 2: web application, MDMS API, MDMS worker and MDMS database inside the system boundary;
HES simulator and mock billing outside it. Component names below are the source files and classes that implement them.

## 1. Web application (`frontend/`)

```mermaid
flowchart TB
    user([MDMS user])

    subgraph web["Web application — Vue 3, TypeScript, PrimeVue"]
        router["Router and guards<br/>src/router/routes.ts, guards.ts, navigation.ts"]
        shell["Application shell<br/>src/layouts/AppShell.vue"]
        session["Session store and OIDC PKCE client<br/>src/features/auth/stores/session.ts, oidc.ts"]
        views["Feature views<br/>src/features/*/views"]
        apiclient["API client<br/>src/shared/api/httpClient.ts, createApi.ts"]
        mock["Mock adapter<br/>src/mocks/adapter.ts"]
        i18n["Localisation<br/>src/shared/i18n (en, ar, fr, zh-Hans, es, ur)"]
        perms["Permission helpers<br/>src/shared/auth/permissions.ts, capabilities.ts"]
    end

    api["MDMS API"]
    sim["HES simulator control API"]

    user --> shell
    shell --> router
    router --> views
    router --> perms
    views --> session
    views --> apiclient
    views --> i18n
    apiclient -->|VITE_API_MODE = mock| mock
    apiclient -->|"JSON over HTTPS, bearer token"| api
    apiclient -->|"VITE_SIM_BASE_URL, demo/test"| sim
    session -->|"OIDC authorization code + PKCE"| idp["Identity provider (Oidc mode)"]
```

| Component | Responsibility |
|---|---|
| Router and guards | Routes listed in `routes.ts`; authentication guard; route permission metadata for administration and audit pages; navigation items hidden by permission. |
| Session store and OIDC client | Local sign-in, token refresh, OIDC authorization code flow with PKCE S256. OIDC tokens stay in memory. |
| Feature views | Screens for dashboard, search, master data, imports, ingestion, measurements, exceptions, VEE rule sets, events, commands, usage, billing delivery, interfaces, reports, users, roles, settings, audit and traceability. |
| API client | HTTP calls to `/api/v1`. `VITE_API_MODE=mock` selects the mock adapter. |
| Localisation | Six locales; Arabic and Urdu use right-to-left layout. |

## 2. MDMS API (`backend/src/Advansys.Mdms.Api`)

```mermaid
flowchart TB
    web["Web application"]
    cis["CIS / asset register"]

    subgraph api["MDMS API — ASP.NET Core"]
        pipeline["Request pipeline<br/>Hosting/Pipeline.cs: correlation id, security headers, problem details"]
        authn["Authentication<br/>Hosting/Security.cs: AuthOptions, AuthGuard, JwtTokenIssuer, UserResolver"]
        endpoints["Minimal API endpoints<br/>Endpoints/Endpoints.cs: /api/v1/*"]
        docs["OpenAPI and Scalar<br/>/openapi/v1.json, /docs when ApiDocs:Enabled"]
        health["Health<br/>/health/live, /health/ready"]
        bootstrap["Administrator bootstrap<br/>Hosting/AdminBootstrap.cs: create-admin"]
        spa["Optional static files<br/>wwwroot and SPA fallback"]
    end

    subgraph app["Application layer — Advansys.Mdms.Application"]
        mediator["In-house mediator<br/>Messaging/Mediator.cs"]
        handlers["Feature handlers<br/>Features/*"]
    end

    subgraph infra["Infrastructure — Advansys.Mdms.Infrastructure"]
        dbaccess["Database access<br/>Data/Database.cs: ProviderRegistry, UnitOfWork, DbSettings"]
        audit["Audit writer<br/>Audit/AuditWriter.cs"]
    end

    db[("MDMS database<br/>schemas hes, mdm")]
    idp["Identity provider"]

    web --> pipeline
    cis -->|"POST /api/v1/sync/master-data"| pipeline
    pipeline --> authn
    authn --> endpoints
    endpoints --> mediator
    mediator --> handlers
    handlers --> dbaccess
    mediator --> audit
    dbaccess -->|"ADO.NET as mdms_app"| db
    authn -.->|"OIDC metadata and signing keys"| idp
    bootstrap --> db
```

| Component | Responsibility |
|---|---|
| Request pipeline | Accepts or creates `X-Correlation-ID`, adds security headers, resolves the application user, maps exceptions to RFC 9457 problem details with a stable `code`. |
| Authentication | Modes `Jwt`, `Oidc`, `None`. Validates configuration at start-up. Maps tokens to active application users and permissions, cached for 15 seconds. |
| Endpoints | Groups: Auth, Master data, Imports, Ingestion, Measurements, Events, Simulated commands, VEE, Exceptions, Usage and billing, Reports, Search, Administration. |
| Mediator | Authorization from `[RequiresPermission]`, validation from `IValidatable`, transaction for commands, audit flush before commit (ADR-0008). |
| Feature handlers | Business operations for each endpoint group. |
| Database access | Selects the provider module from `Mdms:Database:Provider`; unit of work; cached `mdm.app_setting`. |
| Audit writer | Writes hash-chained audit records in the same transaction as the change. |

## 3. MDMS worker (`backend/src/Advansys.Mdms.Worker`)

```mermaid
flowchart TB
    subgraph worker["MDMS worker"]
        host["Loop host<br/>Program.cs: LoopHost"]
        ing["Ingestion loops × IngestionLoops<br/>Loops.cs: IngestionLoop"]
        hes["HES loop<br/>Loops.cs: HesLoop (events, commissioning, commands)"]
        usage["Usage loop<br/>Loops.cs: UsageLoop"]
        billing["Billing loop<br/>Loops.cs: BillingLoop, HttpBillingClient"]
        house["Housekeeping loop<br/>Loops.cs: HousekeepingLoop"]
        arch["Archive loop<br/>Loops.cs: ArchiveLoop"]
        health["Health<br/>/health/live, /health/ready"]
    end

    subgraph app["Application layer"]
        proc["IngestionProcessor + VeeEngine"]
        hesp["HesProcessors"]
        usagep["UsageProcessor + UsageCalculator"]
        archjob["ArchiveJob"]
    end

    db[("MDMS database")]
    mock["Billing receiver (mock billing in test)"]

    host --> ing & hes & usage & billing & house & arch
    ing --> proc
    hes --> hesp
    usage --> usagep
    billing --> usagep
    arch --> archjob
    proc --> db
    hesp --> db
    usagep --> db
    archjob --> db
    house -->|"release stale claims, ensure partitions"| db
    billing -->|"POST /api/billing/determinants, Idempotency-Key"| mock
```

| Loop | Claims | Work |
|---|---|---|
| `ingestion-n` | `hes.read_batch` with status `NEW`, batch size `ingest.claim_batch_size` | Classifies the message, runs VEE, stores IMD, measurement days, interval and register values, exceptions and interface log. |
| `hes-events` | `hes.device_event`, `hes.commissioning`, up to 200 each | Copies events, creates commissioned devices, dispatches approved simulated commands to `hes.command_request`, collects results, expires commands. |
| `usage` | `mdm.usage_request` with status `NEW`, up to 5 | Calculates usage transactions and determinants; queues them when requested. |
| `billing` | `mdm.billing_outbox` due rows with status `PENDING`, up to 20 | Posts payloads with idempotency keys; retries with backoff; marks `DEAD` after permanent errors or `billing.max_attempts`. Skipped when `BillingBaseUrl` is empty. |
| `housekeeping` | — | Releases stale claims older than `ingest.stale_claim_minutes`; ensures partitions once per day. |
| `archive` | — | Exports partitions of tables with an enabled retention policy, verifies files, records `mdm.partition_archive`. Drops only when `ArchiveAllowDrop` is true. |

## 4. MDMS database

```mermaid
flowchart LR
    subgraph db["MDMS database"]
        hes["Schema hes (landing)<br/>meter, read_batch, interval_read, register_read,<br/>device_event, commissioning, command_request, sim_run"]
        mdm["Schema mdm<br/>master data, measurements, VEE, exceptions, usage,<br/>outbox, users and roles, settings, audit"]
        fn["Partition functions<br/>ensure_partitions, drop_archived_partition (PostgreSQL)"]
    end
    sim["HES simulator as mdms_hes (hes_writer)"] -->|"insert landing rows"| hes
    worker["Worker as mdms_app (mdm_app)"] -->|"claim"| hes
    worker --> mdm
    api["API as mdms_app (mdm_app)"] --> mdm
    report["Reporting login mdms_report (mdm_reader)"] -->|"select"| mdm
    worker --> fn
```

The generated PostgreSQL script `database/generated/postgresql/02_tables.sql` creates 56 tables across both schemas.
Roles and grants are in `04_security.sql` (ADR-0004).

## 5. Shared data layer (`shared/src`)

```mermaid
flowchart TB
    infra["Infrastructure and simulator"] --> data["Advansys.Data<br/>SqlDb, DbSession, dialects, bulk load, claims"]
    data --> pg["Advansys.Data.PostgreSql<br/>Npgsql"]
    data --> ms["Advansys.Data.SqlServer<br/>Microsoft.Data.SqlClient"]
    data --> od["Advansys.Data.Odbc<br/>System.Data.Odbc"]
    data --> ora["Advansys.Data.Oracle<br/>provider factory registered by the site; no driver shipped"]
    infra --> landing["Advansys.Mdms.Landing<br/>LandingContract: channel codes, payload hash"]
```

## 6. HES simulator (`hes-simulator/`)

```mermaid
flowchart TB
    subgraph sim["HES simulator — .NET 10"]
        simapi["Control API<br/>Api/SimApi.cs, Api/ManualMessages.cs: /api/v1/sim/*"]
        ui["Control page<br/>control-ui (Vue), served from wwwroot"]
        fleet["Fleet<br/>Generation/Fleet.cs, Services/FleetRegistry.cs"]
        gen["Reading generation and defects<br/>Generation/ReadingGenerator.cs, DefectInjector.cs, MessageFactory.cs"]
        feed["Feed engine<br/>Services/FeedEngine.cs"]
        backfill["Back-fill and scenarios<br/>Services/BackfillService.cs, ScenarioRunner.cs"]
        cmd["Command executor<br/>Services/CommandExecutor.cs"]
        store["Landing store<br/>Data/HesStore.cs"]
        cli["Command line<br/>Cli/SimCli.cs"]
        export["Master-data export<br/>Services/MasterDataExporter.cs"]
    end
    db[("Schema hes")]
    ui --> simapi
    simapi --> feed & backfill
    feed --> gen
    backfill --> gen
    gen --> fleet
    feed --> store
    backfill --> store
    cmd --> store
    store -->|"as mdms_hes"| db
    cli --> backfill
    simapi --> export
```

The simulator refuses to start in the `Production` environment unless `Simulator:AllowInProduction` is true.

## 7. Mock billing (`backend/src/Advansys.Mdms.MockBilling`)

| Component | Responsibility |
|---|---|
| `POST /api/billing/determinants` | Requires `Idempotency-Key`. A repeated key returns the original receipt with `replay: true` and HTTP 200; a new key returns HTTP 201. |
| Receipt store | Appends receipts to `receipts.jsonl` in `MockBilling:DataDirectory`. |
| Outage control | `/admin/outage` makes the receiver return HTTP 503 to exercise retries. |
| API key check | When `MockBilling:ApiKey` is set, `/api` requests need a matching `X-Api-Key`. |
| Health | `/health/live`, `/health/ready` (receipt directory writable). |

The contract is a proposal (Q-06).
