# Technology and libraries inventory

Last updated: 2026-12-10. Versions are pinned in `global.json` and `Directory.Packages.props`.
Licences were read from each package's `.nuspec` licence expression in the local NuGet cache, not from memory.
Database runtime editions, provider drivers and redistribution terms are separate licensing decisions (Q-09).

## In use

| Component | Version | Licence (source) | Used for | Rationale |
|---|---|---|---|---|
| .NET SDK / runtime | 10.0.300 SDK (net10.0) | MIT | All server code, tools, tests | LTS; required by the brief |
| Npgsql | 10.0.4 | PostgreSQL (nuspec) | PostgreSQL provider module: connections, binary COPY | Reference .NET driver; 10.x line matches .NET 10 LTS (11.0.0 exists, not adopted) |
| Microsoft.Extensions.Hosting | 10.0.16 | MIT (nuspec) | Worker host | Built-in generic host; 10.x line matches the runtime |
| Microsoft.AspNetCore.OpenApi | 10.0.16 | MIT (nuspec) | OpenAPI 3.1 document for the API (`/openapi/v1.json`) | Built into ASP.NET Core 10; no Swashbuckle/NSwag. Pulls Microsoft.OpenApi 2.13.0 (MIT) |
| Scalar.AspNetCore | 3.2.1 | MIT (nuspec) | API reference UI at `/docs`, Mars theme (ADR-0007) | Owner choice; bundle served locally (no CDN). Newest release >= 2 weeks old |
| xunit.v3 | 4.0.4 | Apache-2.0 (nuspec) | Unit and integration tests | Required test framework (xUnit) |
| xunit.runner.visualstudio | 4.0.2 | Apache-2.0 (nuspec) | IDE test discovery | |
| Microsoft.NET.Test.Sdk | 18.13.0 | MIT (nuspec) | Test host | |
| Testcontainers.PostgreSql / Testcontainers | 4.17.0 | MIT (nuspec) | Disposable PostgreSQL for integration tests | Fresh database per test run |
| Docker.DotNet.Enhanced (transitive of Testcontainers) | per lock | MIT (nuspec) | Docker API client | |
| PostgreSQL server image | `postgres:16-alpine` | PostgreSQL licence | Local/test database | Minimum supported major (A-02) |
| Python (tooling only) | 3.14.3, standard library only | PSF | Reference extraction, local env generator | Not shipped |

Transitive packages are not yet enumerated; an SBOM (CycloneDX) is planned in CI (M5).

## Explicitly excluded (brief §2)
MediatR, AutoMapper, Entity Framework Core, Dapper, FluentAssertions v8.

## Frontend (M4a — versions pinned in `frontend/package.json` / lockfile)

| Component | Version | Licence (package.json) | Used for |
|---|---|---|---|
| Vue | 3.5.46 | MIT | UI |
| Vite | 8.4.0 | MIT | Bundler |
| TypeScript | 5.9.3 | Apache-2.0 | Strict typing |
| Vue Router / Pinia | 4.6.3 / 3.0.4 | MIT | Routing / session |
| PrimeVue / @primeuix/themes / primeicons | 4.5.4 / 1.2.5 / 7.0.0 | MIT | Components / theme / icons |
| Apache ECharts / vue-echarts | 5.6.0 / 7.0.3 | Apache-2.0 / MIT | Charts |
| vue-i18n | 11.1.12 | MIT | Six locales |
| Vitest / Playwright | 3.2.4 / 1.57.0 | MIT / Apache-2.0 | Unit / browser tests |

Manrope font asset: **not bundled yet** (SIL OFL when supplied). No CDN runtime assets.

## Planned, not yet added (versions to be pinned and licences verified when added)
Microsoft.Data.SqlClient, Oracle.ManagedDataAccess.Core (Oracle Free Use Terms — redistribution to be checked),
System.Data.Odbc, OpenTelemetry, Keycloak (local reference IdP).
