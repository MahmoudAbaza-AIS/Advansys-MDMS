# C4 model — level 4: code (MDMS-30)

Status: describes the working tree of this build on 2026-12-21. Levels 1–2: [c4-initial.md](c4-initial.md).
Level 3: [c4-components.md](c4-components.md).

Level 4 shows the main classes of the components that carry the core flows. Diagrams use Mermaid class diagrams.

## 1. Project dependencies

```mermaid
flowchart BT
    Domain["Advansys.Mdms.Domain"]
    App["Advansys.Mdms.Application"]
    Infra["Advansys.Mdms.Infrastructure"]
    Api["Advansys.Mdms.Api"]
    Worker["Advansys.Mdms.Worker"]
    Mock["Advansys.Mdms.MockBilling"]
    Data["Advansys.Data"]
    Pg["Advansys.Data.PostgreSql"]
    Ms["Advansys.Data.SqlServer"]
    Odbc["Advansys.Data.Odbc"]
    Ora["Advansys.Data.Oracle"]
    Landing["Advansys.Mdms.Landing"]
    Sim["Advansys.HesSim.Service"]
    DbModel["Advansys.Mdms.DbModel"]
    DbTool["Advansys.Mdms.DbTool"]
    Load["Advansys.Mdms.Load (tools/load)"]

    App --> Domain
    App --> Data
    App --> Landing
    Infra --> App
    Infra --> Data
    Infra --> Pg
    Infra --> Ms
    Infra --> Odbc
    Infra --> Ora
    Api --> Infra
    Worker --> Infra
    Pg --> Data
    Ms --> Data
    Odbc --> Data
    Ora --> Data
    Sim --> Data
    Sim --> Pg
    Sim --> Landing
    Sim --> Domain
    DbTool --> DbModel
    DbTool --> Data
    DbTool --> Pg
    DbTool --> Ms
    Load --> Worker
    Load --> Infra
    Load --> DbTool
    Load --> Landing
    Load --> Pg
```

`Advansys.Mdms.MockBilling` has no project reference to the other MDMS projects. The Domain project references no
other project.

## 2. Request dispatch and security (API)

```mermaid
classDiagram
    class IMediator {
        +Send(request, ct) Task
    }
    class Mediator {
        +Send(request, ct) Task
        -Describe(requestType) RequestInfo
    }
    class IRequest~TResponse~
    class IQuery~TResponse~
    class ICommand~TResponse~
    class IRequestHandler~TRequest, TResponse~ {
        +Handle(request, ct) Task
    }
    class IValidatable {
        +Validate() IEnumerable~FieldError~
    }
    class RequiresPermissionAttribute {
        +Permission string
    }
    class AllowAnonymousRequestAttribute
    class AuthOptions {
        +Mode string
        +SigningKey string
        +Authority string
        +ClientId string
        +AllowNoAuthDemo bool
    }
    class AuthGuard {
        +Validate(options, env)
    }
    class JwtTokenIssuer {
        +Issue(userId, username, roles)
    }
    class UserResolver {
        +ResolveAsync(principal, ct) Task
        +Clear()
    }
    class HttpCurrentUser {
        +Permissions IReadOnlySet
        +Has(permission) bool
    }
    class IUnitOfWork
    class UnitOfWork
    class IAuditWriter
    class AuditWriter

    IMediator <|.. Mediator
    IRequest <|-- IQuery
    IRequest <|-- ICommand
    Mediator --> IRequestHandler : invokes
    Mediator --> IValidatable : validates
    Mediator --> RequiresPermissionAttribute : checks
    Mediator --> IUnitOfWork : transaction for commands
    Mediator --> IAuditWriter : flush before commit
    IUnitOfWork <|.. UnitOfWork
    IAuditWriter <|.. AuditWriter
    Mediator --> HttpCurrentUser : permissions
    UserResolver --> HttpCurrentUser : SignIn
    UserResolver --> AuthOptions
    AuthGuard --> AuthOptions
    JwtTokenIssuer --> AuthOptions
```

Behaviour order in `Mediator.Send`: authorization, validation, then for commands a transaction in which audit
records are flushed before commit. Nested commands join the open transaction.

## 3. Ingestion and VEE

```mermaid
classDiagram
    class IngestionLoop {
        +DrainOnceAsync(ct) Task~int~
        -RunOnceAsync(ct) Task~int~
    }
    class LoopBase {
        +Name string
        +LastBeat DateTimeOffset
        +DrainOnceAsync(ct) Task~int~
    }
    class IngestionProcessor {
        +ProcessAsync(session, batchId, readDate, rules, now, ct) Task~BatchOutcome~
        +LoadActiveRulesAsync(session, ct) Task~ActiveRules~
        +FailAsync(...)
    }
    class VeeEngine {
        +ValidateInterval(rules, input)
        +ValidateRegister(rules, input)
    }
    class Estimator
    class VeeRule {
        +Param(name, fallback) decimal
        +Text(name, fallback) string
    }
    class LandingContract {
        +ElecActive
        +ElecReactive
        +ElecRegister
        +WaterVolume
        +WaterRegister
        +PayloadHash(intervals, registers) string
    }
    class LocalCalendar {
        +DayBoundsUtc(date)
        +IntervalCount(date, minutes) int
        +LocalDateOf(utc) DateOnly
    }
    class IPartitionMaintenance {
        +EnsureAsync(session, from, to, ct)
    }
    class PartitionMaintenance
    class ISettings {
        +GetAsync(key, fallback, ct)
    }
    class DbSettings

    LoopBase <|-- IngestionLoop
    IngestionLoop --> IngestionProcessor
    IngestionLoop --> ISettings
    IngestionLoop --> IPartitionMaintenance
    IngestionProcessor --> VeeEngine
    IngestionProcessor --> LandingContract
    IngestionProcessor --> LocalCalendar
    VeeEngine --> VeeRule
    VeeEngine --> Estimator
    IPartitionMaintenance <|.. PartitionMaintenance
    ISettings <|.. DbSettings
```

## 4. Usage calculation and billing delivery

```mermaid
classDiagram
    class UsageLoop
    class BillingLoop
    class UsageProcessor {
        +RequestClaim ClaimSpec
        +OutboxClaim ClaimSpec
        +ProcessRequestAsync(session, requestId, allowEstimated, now, ct)
        +DeliverAsync(session, client, outboxId, maxAttempts, now, worker, ct)
        +QueueAsync(session, txnId, now, ct)
        +PayloadAsync(session, txnId, ct)
    }
    class UsageCalculator {
        +Calculate(input, calendar)
    }
    class IBillingClient {
        +DeliverAsync(idempotencyKey, payloadJson, correlationId, ct)
    }
    class HttpBillingClient
    class WorkerOptions {
        +BillingBaseUrl string
        +BillingApiKey string
        +BillingTimeoutSeconds int
    }

    UsageLoop --> UsageProcessor
    BillingLoop --> UsageProcessor
    BillingLoop --> IBillingClient
    IBillingClient <|.. HttpBillingClient
    HttpBillingClient --> WorkerOptions
    UsageProcessor --> UsageCalculator
```

## 5. Archive before drop

```mermaid
classDiagram
    class ArchiveLoop
    class ArchiveJob {
        +RunAsync(session, options, ct) Task~ArchiveRunResult~
        +HashFileAsync(path, ct)
    }
    class ArchiveOptions {
        +Directory string
        +AllowDrop bool
        +StartedBy string
    }
    class IPartitionArchiveStore {
        +TryLockAsync()
        +ListPartitionsAsync()
        +WriteRowsAsync()
        +CountRowsAsync()
        +DropArchivedAsync()
    }
    class PartitionArchiveStore
    class WorkerOptions {
        +ArchiveDirectory string
        +ArchiveAllowDrop bool
        +ArchiveIntervalSeconds int
    }

    ArchiveLoop --> ArchiveJob
    ArchiveLoop --> WorkerOptions
    ArchiveJob --> ArchiveOptions
    ArchiveJob --> IPartitionArchiveStore
    IPartitionArchiveStore <|.. PartitionArchiveStore
```

`PartitionArchiveStore.DropArchivedAsync` calls `mdm.drop_archived_partition` on PostgreSQL and returns
`NotSupported` on other providers.

## 6. Data access

```mermaid
classDiagram
    class SqlDb {
        +OpenAsync(ct) Task~DbSession~
        +BulkLoadAsync(table, rows, ct)
    }
    class DbSession {
        +QueryAsync()
        +ExecuteAsync()
        +ScalarAsync()
        +ClaimAsync()
        +BulkLoadAsync()
        +BeginAsync()
        +CommitAsync()
    }
    class IDbProviderModule
    class ISqlDialect
    class PostgreSqlModule
    class SqlServerModule
    class OdbcModule
    class OracleModule
    class DatabaseOptions {
        +Provider string
        +ConnectionString string
        +OdbcTarget string
        +OracleProviderInvariantName string
        +CommandTimeoutSeconds int
    }
    class ProviderRegistry {
        +Create(options) SqlDb
        +Read(configuration) DatabaseOptions
    }
    class BulkTable
    class ClaimSpec

    SqlDb --> DbSession
    SqlDb --> IDbProviderModule
    IDbProviderModule <|.. PostgreSqlModule
    IDbProviderModule <|.. SqlServerModule
    IDbProviderModule <|.. OdbcModule
    IDbProviderModule <|.. OracleModule
    IDbProviderModule --> ISqlDialect
    ProviderRegistry --> DatabaseOptions
    ProviderRegistry --> SqlDb
    DbSession --> BulkTable
    DbSession --> ClaimSpec
```

## 7. Domain model

| Area | Classes | File |
|---|---|---|
| Time | `LocalCalendar` | `backend/src/Advansys.Mdms.Domain/Time/LocalCalendar.cs` |
| VEE | `VeeEngine`, `VeeRule`, `Estimator`, input and result records | `backend/src/Advansys.Mdms.Domain/Vee/` |
| Usage | `UsageCalculator` | `backend/src/Advansys.Mdms.Domain/Usage/UsageCalculator.cs` |
| Audit | `AuditHash` | `backend/src/Advansys.Mdms.Domain/Audit/AuditHash.cs` |

VEE rule order and parameters are proposals (Q-07); see
[vee-and-ingestion-rules.md](../technical/vee-and-ingestion-rules.md).

## 8. Database tables

The generated PostgreSQL script defines these tables:

- Schema `hes`: `meter`, `read_batch`, `interval_read`, `register_read`, `device_event`, `commissioning`,
  `command_request`, `sim_run`.
- Schema `mdm`: `schema_version`, `uom`, `district`, `tariff`, `device_config`, `config_channel`, `tou_schedule`,
  `tou_period`, `interface_def`, `app_setting`, `retention_policy`, `partition_archive`, `account`,
  `service_point`, `device`, `measuring_component`, `install_event`, `inbound_message`, `imd`,
  `measurement_day`, `interval_value`, `interval_change`, `register_value`, `app_user`, `app_role`,
  `app_permission`, `role_permission`, `user_role`, `refresh_token`, `vee_rule_set`, `vee_rule`,
  `vee_exception`, `exception_history`, `device_event`, `remote_command`, `usage_request`, `usage_txn`,
  `usage_determinant`, `usage_issue`, `usage_txn_device`, `billing_outbox`, `interface_message`, `import_job`,
  `import_error`, `migration_batch`, `job_run`, `audit_log`.

Column definitions: [data dictionary](../database/data-dictionary.md). Relationships: [ERD](../database/erd.md).
Both are generated from `database/model/MdmsModel.cs`.
