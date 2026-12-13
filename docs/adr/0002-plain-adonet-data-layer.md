# ADR-0002 Plain ADO.NET through Advansys.Data with provider dialects

Status: Accepted · Date: 2026-12-10 · Adopts prior-build ADR-014 (precedence rule 3 of the brief)

## Context
The brief forbids EF Core, Dapper, MediatR and AutoMapper and requires native PostgreSQL, SQL Server and
Oracle plus ODBC. Hot paths (landing, claims, interval storage) are set-based with provider-specific bulk loads.

## Decision
- `shared/src/Advansys.Data` holds provider-neutral pieces: `ISqlDialect`, `IDbProviderModule`, `SqlDb`/`DbSession`,
  the `@name` parameter rewriter (skips literals, quoted identifiers, comments; expands lists; positional for ODBC)
  and a name-based record mapper.
- Each provider is a separate module/assembly (`Advansys.Data.PostgreSql`, later `.SqlServer`, `.Oracle`, `.Odbc`)
  supplying the dialect (paging, `RETURNING`/`OUTPUT`, row claim, booleans), connection factory, bulk loader and
  script splitter. Provider types never leak into Application or Domain.
- Row claims are a dialect concern (`ClaimSpec`): PostgreSQL uses `UPDATE … WHERE key IN (SELECT … FOR UPDATE SKIP LOCKED) RETURNING`.
- Compilation, runtime verification and ODBC driver/database pairs are tracked separately per provider.

## Consequences
More hand-written SQL, all of it covered by integration tests per provider. Only the PostgreSQL module exists
after session 1; SQL Server, Oracle and ODBC modules are M3 work and are reported NOT RUN until tested.
