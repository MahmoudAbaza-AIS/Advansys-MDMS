# ADR-0009 Layer boundaries for data access

Status: **Proposed**. The owner decides item (a). Items (b) and (c) are implemented. Date: 2026-12-21. Decided by:
manager decision 6 (Clean Architecture, CQRS, in-house mediator), decision 16 (configurable providers), ADR-0002.

## Context

The 2026-12-16 gap matrix found three places where data access crosses the layers that decision 6 implies:

| Item | Finding (2026-12-16) |
|---|---|
| (a) | Handler SQL lives in the Application layer. Handlers run SQL text through the provider-neutral `DbSession` of `Advansys.Data` (14 files counted on 2026-12-16; 18 Application files with SQL calls and 103 handler methods counted on 2026-12-21). |
| (b) | The API host ran the readiness query with `SqlDb` directly (`Api/Program.cs`, `Hosting/Pipeline.cs`). `UserResolver` in `Api/Hosting/Security.cs` also ran the sign-in user and role queries. |
| (c) | The HES simulator referenced `Advansys.Data.PostgreSql` directly and refused any other provider. This conflicts with decision 16 as well as decision 6. |

ADR-0002 already says that provider types never reach Application or Domain, and that `Advansys.Data` holds the
provider-neutral pieces (`ISqlDialect`, `SqlDb`, `DbSession`). It does not say which layer may hold SQL text.

## Decision

### (a) Handler SQL. Owner decision needed, Option 1 proposed

| Option | Rule | Consequence |
|---|---|---|
| **1 (proposed)** | Application handlers may hold portable SQL text and run it through `DbSession` (`Advansys.Data` core only). Provider packages and provider modules (`Advansys.Data.PostgreSql`, `.SqlServer`, `.Odbc`, `.Oracle`) stay in Infrastructure and the host composition roots. Dialect differences go through `ISqlDialect`, never through `if provider ==` in a handler. | No code change. This is the ADR-014 model that ADR-0002 adopts: one query per handler, close to its use case. The architecture test keeps the boundary. |
| 2 | Application holds no SQL. Every query moves behind repository or query-service interfaces implemented in Infrastructure. | Large refactor: 18 files and 103 handler methods (count of 2026-12-21). It adds a layer of interfaces without changing behaviour. It needs a full retest on PostgreSQL and SQL Server. |

**Until the owner decides, Option 1 is the documented boundary and the architecture test enforces it.** If the owner
chooses Option 2, the test `Application_and_Domain_source_use_no_provider_namespace` is tightened to also forbid
`DbSession`, and the refactor is planned as its own work package.

### (b) API host. Implemented

- The API holds no SQL and uses no data-access type (`SqlDb`, `DbSession`, `Advansys.Data.*`).
- Readiness: `IReadinessProbe` (Application, `Common/HostServices.cs`) is implemented by
  `DatabaseReadinessProbe` (Infrastructure, `Data/HostServices.cs`). `/health/ready` maps the result to 200 or 503.
  The response body is unchanged.
- Sign-in user lookups: `IUserDirectory` is implemented by `UserDirectory` (Infrastructure). `UserResolver` keeps
  the claim mapping, the cache and the SSO provisioning rule (Q-16). It no longer holds SQL.
- Both are registered in `AddMdmsCore` (the composition root).

### (c) HES simulator. Implemented

- `Simulator:Database:Provider` selects `PostgreSql` or `SqlServer` through `HesDatabase.Module`. It uses the same
  `Advansys.Data` modules as the backend. Any other value is refused with the list of supported values.
- The one provider-specific statement, partition creation, branches on `ISqlDialect.Kind`:
  `hes.ensure_partitions(...)` on PostgreSQL, `EXEC mdm.usp_ensure_partitions` on SQL Server (granted to
  `hes_writer`).
- The simulator tests run on both providers (`MDMS_SIM_PROVIDER=SqlServer`). Oracle and ODBC are not offered for
  the simulator. Oracle is blocked by Q-09.

## Enforcement

`backend/tests/Advansys.Mdms.Architecture.Tests` (BCL and xUnit only, no project references) reads every `*.csproj`
and the relevant source files. It fails when:
- Domain references any project or package;
- Application or Api references a provider package (`Npgsql`, `Microsoft.Data.SqlClient`, `System.Data.Odbc`,
  `Oracle.*`) or a provider module;
- the Application project graph reaches a provider module through any project reference;
- Application or Domain source imports a provider namespace;
- Api source contains `SqlDb`, `DbSession`, `Advansys.Data.*` or provider type names;
- a provider package is referenced anywhere except its provider module, test projects and the database tools.

The test was checked against injected violations: a `SqlDb` field in the Api and an `Npgsql` reference in
Application. Three tests failed, and the suite passed again after the violations were removed (Phase F evidence).

## Consequences

- Decision 6 can be scored MET when the owner accepts Option 1, or when Option 2 is chosen and completed.
- Hosts (Api, Worker, HesSim, MockBilling) and tools (`dbtool`, the load generator) are composition roots. They may
  reference provider modules. The Api references only Infrastructure.
