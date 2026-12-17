# ADR-0008 In-house mediator for CQRS (no MediatR)

Status: Accepted (documents existing code) · Date: 2026-12-16 · Decided by: manager decisions 4 and 6; recorded by engineering

This ADR was written after the code. It records what
`backend/src/Advansys.Mdms.Application/Messaging/Mediator.cs` does today. The code already cites it
(`Mediator.cs:65`).

## Context
- Decision 6 requires Clean Architecture with CQRS and an **in-house** mediator.
- Decision 4 bans MediatR because of its commercial licence (v13+). We also want one place that handles
  authorization, validation, transactions and audit, so that individual handlers cannot skip them.

## Decision
One file of about 180 lines in the Application layer provides:

| Element | Purpose |
|---|---|
| `IRequest<TResponse>` | Marker interface for a request with exactly one handler. |
| `IQuery<TResponse>` | Read-only request. Runs **without** a transaction. |
| `ICommand<TResponse>` | State-changing request. Runs in **one database transaction** together with its audit records. |
| `IRequestHandler<TRequest,TResponse>` | Handler contract (`Handle(request, ct)`). |
| `IValidatable` | Optional `Validate()` that returns `FieldError`s. Checked before the handler runs. |
| `[RequiresPermission("code")]` | Permission needed by the request. When several attributes are present, **all** are required. |
| `[AllowAnonymousRequest]` | Request may run with no signed-in user (sign-in, refresh, auth configuration). |
| `IMediator.Send` | The only entry point. |
| `AddMediator(assemblies)` | Scans the given assemblies and registers every `IRequestHandler<,>` as **scoped**. Called from `Infrastructure/DependencyInjection.cs:29` with the Application assembly. |

`Mediator.Send` runs a fixed pipeline. Behaviours are listed outermost first:

1. **Authorization.** If the request is not anonymous and the user is not authenticated →
   `AppException.Unauthorized()`. For each required permission that `ICurrentUser.Has` does not grant →
   `AppException.Forbidden(permission)`.
2. **Validation.** For `IValidatable` requests, any errors → `AppException.Validation(errors)`.
3. **Transaction (commands only).** `IUnitOfWork.BeginAsync` returns `true` only for the outermost call, so
   nested commands join the open transaction. When the outermost handler succeeds:
   `IAuditWriter.FlushAsync` (audit rows written **inside** the same transaction) → `CommitAsync` →
   `audit.Committed()`. On any exception the outermost call does `RollbackAsync` → `audit.RolledBack()` and
   rethrows. `unitOfWork.Leave(outermost)` always runs.

Request metadata (handler type, command or query, permissions, anonymous flag, and a typed invoker delegate)
is computed once per request type by reflection and cached in a `ConcurrentDictionary`. Dispatch uses that
compiled delegate, with no per-call reflection.

Size at 2026-12-16: 38 command types, 49 query types, 89 distinct handler registrations (grep of
`backend/src`). Four request types are anonymous.

## Consequences
- Data and audit trail commit or roll back together, so a successful command can never lack its audit entry.
- Permissions are declared on the request type and enforced centrally. A handler cannot forget the check.
  Admin-editable roles work because checks use permission codes, not role names.
- Queries carry no transaction overhead.
- No notifications/publish, streaming or open-generic pipeline behaviours. Adding any of these is a change
  to this file and needs a new ADR revision.
- A request with no registered handler fails at the first `Send` (`GetRequiredService`), not at startup.
  A startup self-check is a possible follow-up.
- Unit tests for the pipeline (authorization, validation, nested-transaction, rollback-discards-audit) do
  not exist yet. The pipeline is exercised indirectly by `backend/tests/Advansys.Mdms.Integration.Tests`.
