# Technology and libraries inventory (MDMS-32)

Last updated: 2026-12-21. This inventory describes the working tree of this build.

Sources checked:

- `global.json`, `Directory.Build.props`, `Directory.Packages.props` and every `*.csproj`.
- `dotnet list Advansys.Mdms.slnx package --include-transitive`, run on 2026-12-21. The solution does not include
  `tools/load/Advansys.Mdms.Load`, which references `Testcontainers.PostgreSql` and
  `Microsoft.Extensions.Logging.Abstractions` at the versions pinned in `Directory.Packages.props`.
- NuGet licence expressions read from the `.nuspec` files in the local NuGet cache.
- `frontend/package.json`, `frontend/package-lock.json`, `hes-simulator/control-ui/package.json` and
  `hes-simulator/control-ui/package-lock.json` (lockfile version 3), and `npm ls --all` in both folders.
- Dockerfiles under `deploy/docker/` and `shared/tests/odbc/`, and `deploy/docker-compose.yml`.

Licences that could not be read from package metadata are marked **unknown**. Database runtime editions and paid
options are separate licensing decisions (Q-09).

## 1. Platform and tools

| Component | Version observed | Licence | Where used | Why chosen |
|---|---|---|---|---|
| .NET SDK | 10.0.300 (`global.json`, `rollForward: latestPatch`); `dotnet --version` reports 10.0.300 | MIT | Build of all .NET projects | .NET 10 LTS, required by the project rules |
| .NET target framework | `net10.0` (`Directory.Build.props`) | MIT | All .NET projects | Same |
| ASP.NET Core runtime | 10.0.8 installed on the development machine; container runtime image `mcr.microsoft.com/dotnet/aspnet:10.0` | MIT | API, worker, mock billing, simulator | Web host and generic host |
| Test runner | Microsoft.Testing.Platform (`global.json`) | MIT | `dotnet test --project` | Project test configuration |
| Node.js | v24.13.0 on the development machine; build image `node:22-bookworm-slim` | MIT | Frontend and simulator control UI builds | Vite toolchain |
| npm | 11.6.2 on the development machine | Artistic-2.0. The installed `node_modules/npm/package.json` declares `Artistic-2.0`, its `LICENSE` file says "Licensed on the terms of The Artistic License 2.0", and `npm view npm@11.6.2 license` returns `Artistic-2.0` | `npm ci` for both front ends | Lockfile installs |
| Docker | 29.10.1 (Docker Desktop) | Docker Desktop subscription terms apply to commercial use: **licence terms not verified here** | Local PostgreSQL, Testcontainers, Compose | Disposable databases and local stack |
| Python | 3.14.3 (`py --version`), standard library for repository scripts | PSF | `deploy/scripts/new-local-env.py`, demo seeding | Tooling only; not shipped with the application |
| python-docx | 1.2.0, with lxml 6.1.3, installed for the local Python interpreter | python-docx: MIT; lxml: BSD-3-Clause (installed package metadata) | `tools/docs/build_word.py`: generation of the Word files under `docs/word/` on the Advansys template | Tooling only |
| PowerShell | Windows PowerShell / PowerShell scripts in `deploy/windows/` | MIT (PowerShell 7); Windows PowerShell is part of Windows | Windows publish and service scripts | Windows Server deployment |

## 2. Direct .NET packages

Versions are pinned centrally in `Directory.Packages.props`. Central transitive pinning is enabled.

| Package | Version | Licence (nuspec) | Where used | Why chosen |
|---|---|---|---|---|
| Npgsql | 10.0.4 | PostgreSQL | `Advansys.Data.PostgreSql`: connections and binary COPY; simulator; dbtool | .NET driver for PostgreSQL, the default provider |
| Microsoft.Data.SqlClient | 7.1.2 | MIT | `Advansys.Data.SqlServer`; SQL Server tests | Driver for the SQL Server provider |
| System.Data.Odbc | 10.0.15 | MIT | `Advansys.Data.Odbc` | ODBC provider module |
| Microsoft.Extensions.Hosting | 10.0.16 | MIT | Transitive in this listing; generic host support | Matches the .NET 10 runtime |
| Microsoft.Extensions.Hosting.WindowsServices | 10.0.16 | MIT | API, worker, mock billing, simulator (`UseWindowsService`) | Run hosts as Windows services |
| Microsoft.AspNetCore.OpenApi | 10.0.16 | MIT | API: `/openapi/v1.json` | Built-in OpenAPI generation |
| Scalar.AspNetCore | 3.2.1 | MIT | API: reference UI at `/docs` | ADR-0007 |
| Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.16 | MIT | API: bearer token validation for Jwt and Oidc modes | Standard ASP.NET Core authentication |
| Microsoft.Extensions.DependencyInjection.Abstractions | 10.0.16 | MIT | Application layer | Dependency injection contracts |
| Microsoft.Extensions.DependencyInjection | 10.0.16 | MIT | Domain tests | In-house mediator tests |
| Microsoft.Extensions.Logging.Abstractions | 10.0.16 | MIT | Application layer; load harness | Logging contracts |
| ClosedXML | 0.105.1 | MIT | Application layer: XLSX master-data import and templates | Reads and writes XLSX without Office |
| Microsoft.Bcl.Cryptography | 10.0.16 | MIT | Transitive pin. `Directory.Packages.props` notes that Microsoft.IdentityModel.Tokens 8.19.2 brings 10.0.2, associated with advisory GHSA-jhxf-6qff-p2jg | Override a transitive version |
| Microsoft.NET.Test.Sdk | 18.13.0 | MIT | Test projects | Test host |
| xunit.v3 | 4.0.4 | Apache-2.0 | Test projects | Test framework |
| xunit.runner.visualstudio | 4.0.2 | Apache-2.0 | Test projects | Test discovery |
| Testcontainers.PostgreSql | 4.17.0 | MIT | Database, integration and simulator tests; load harness | Disposable PostgreSQL |
| Testcontainers.MsSql | 4.17.0 | MIT | Database and integration tests | Disposable SQL Server |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.16 | MIT | Integration tests | Hosts the API in tests |

## 3. All resolved NuGet packages, including transitive dependencies

`dotnet list Advansys.Mdms.slnx package --include-transitive` returned 111 package/version pairs: 17 referenced
directly by at least one project and 94 present only as transitive dependencies. Licence expressions by count:
MIT 98, Apache-2.0 11, PostgreSQL 1, licence file 1.

| Package | Version | Licence (nuspec) | Referenced directly by | Pulled in transitively by |
|---|---|---|---|---|
| `BouncyCastle.Cryptography` | 2.7.0 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Integration.Tests` |
| `ClosedXML` | 0.105.1 | MIT | `Advansys.Mdms.Application` | `Advansys.Mdms.Api`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `ClosedXML.Parser` | 2.0.0 | MIT | — | `Advansys.Mdms.Api`, `Advansys.Mdms.Application`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `Docker.DotNet.Enhanced` | 4.3.3 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Docker.DotNet.Enhanced.Handler.Abstractions` | 4.3.3 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Docker.DotNet.Enhanced.LegacyHttp` | 4.3.3 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Docker.DotNet.Enhanced.NativeHttp` | 4.3.3 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Docker.DotNet.Enhanced.NPipe` | 4.3.3 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Docker.DotNet.Enhanced.Unix` | 4.3.3 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Docker.DotNet.Enhanced.X509` | 4.3.3 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Integration.Tests` |
| `DocumentFormat.OpenXml` | 3.1.1 | MIT | — | `Advansys.Mdms.Api`, `Advansys.Mdms.Application`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `DocumentFormat.OpenXml.Framework` | 3.1.1 | MIT | — | `Advansys.Mdms.Api`, `Advansys.Mdms.Application`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `ExcelNumberFormat` | 1.1.0 | MIT | — | `Advansys.Mdms.Api`, `Advansys.Mdms.Application`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `Microsoft.ApplicationInsights` | 2.23.0 | MIT | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 10.0.16 | MIT | `Advansys.Mdms.Api` | `Advansys.Mdms.Integration.Tests` |
| `Microsoft.AspNetCore.Mvc.Testing` | 10.0.16 | MIT | `Advansys.Mdms.Integration.Tests` | — |
| `Microsoft.AspNetCore.OpenApi` | 10.0.16 | MIT | `Advansys.Mdms.Api` | `Advansys.Mdms.Integration.Tests` |
| `Microsoft.AspNetCore.TestHost` | 10.0.16 | MIT | — | `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Bcl.AsyncInterfaces` | 6.0.0 | MIT | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Bcl.Cryptography` | 10.0.16 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Api`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `Microsoft.CodeCoverage` | 18.13.0 | MIT | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Data.SqlClient` | 7.1.2 | MIT | `Advansys.Data.SqlServer` | `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Api`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `Microsoft.Data.SqlClient.Extensions.Abstractions` | 7.1.2 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Api`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `Microsoft.Data.SqlClient.Internal.Logging` | 7.1.2 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Api`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `Microsoft.Data.SqlClient.SNI.runtime` | 7.1.2 | Licence file LICENSE.txt (Microsoft Software License Terms for Microsoft.Data.SqlClient.SNI Library) | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Api`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `Microsoft.Extensions.Caching.Abstractions` | 9.0.21 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Caching.Memory` | 9.0.21 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Configuration` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Configuration.Abstractions` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Configuration.Binder` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Configuration.CommandLine` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Configuration.EnvironmentVariables` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Configuration.FileExtensions` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Configuration.Json` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Configuration.UserSecrets` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.DependencyInjection` | 10.0.16 | MIT | `Advansys.Mdms.Domain.Tests` | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.DependencyInjection.Abstractions` | 10.0.16 | MIT | `Advansys.Mdms.Application` | `Advansys.Data.Odbc.Tests`, `Advansys.Data.PostgreSql`, `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.DependencyModel` | 10.0.16 | MIT | — | `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Diagnostics` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Diagnostics.Abstractions` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.FileProviders.Abstractions` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.FileProviders.Physical` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.FileSystemGlobbing` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Hosting` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Hosting.Abstractions` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Hosting.WindowsServices` | 10.0.16 | MIT | `Advansys.HesSim.Service`, `Advansys.Mdms.Api`, `Advansys.Mdms.MockBilling`, `Advansys.Mdms.Worker` | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Logging` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Logging.Abstractions` | 10.0.16 | MIT | `Advansys.Mdms.Application` | `Advansys.Data.Odbc.Tests`, `Advansys.Data.PostgreSql`, `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Logging.Configuration` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Logging.Console` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Logging.Debug` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Logging.EventLog` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Logging.EventSource` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Options` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Options` | 9.0.21 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool` |
| `Microsoft.Extensions.Options.ConfigurationExtensions` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Primitives` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Extensions.Primitives` | 9.0.21 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool` |
| `Microsoft.IdentityModel.Abstractions` | 8.16.0 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Worker` |
| `Microsoft.IdentityModel.Abstractions` | 8.19.2 | MIT | — | `Advansys.Mdms.Api`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.IdentityModel.JsonWebTokens` | 8.16.0 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Worker` |
| `Microsoft.IdentityModel.JsonWebTokens` | 8.19.2 | MIT | — | `Advansys.Mdms.Api`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.IdentityModel.Logging` | 8.16.0 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Worker` |
| `Microsoft.IdentityModel.Logging` | 8.19.2 | MIT | — | `Advansys.Mdms.Api`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.IdentityModel.Protocols` | 8.16.0 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Worker` |
| `Microsoft.IdentityModel.Protocols` | 8.19.2 | MIT | — | `Advansys.Mdms.Api`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.IdentityModel.Protocols.OpenIdConnect` | 8.16.0 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Worker` |
| `Microsoft.IdentityModel.Protocols.OpenIdConnect` | 8.19.2 | MIT | — | `Advansys.Mdms.Api`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.IdentityModel.Tokens` | 8.16.0 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Worker` |
| `Microsoft.IdentityModel.Tokens` | 8.19.2 | MIT | — | `Advansys.Mdms.Api`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.NET.Test.Sdk` | 18.13.0 | MIT | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` | — |
| `Microsoft.OpenApi` | 2.13.0 | MIT | — | `Advansys.Mdms.Api`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.SqlServer.Server` | 1.0.0 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Api`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `Microsoft.Testing.Extensions.Telemetry` | 2.5.3 | MIT | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Testing.Extensions.TrxReport.Abstractions` | 2.5.3 | MIT | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Testing.Platform` | 2.5.3 | MIT | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Testing.Platform.MSBuild` | 2.5.3 | MIT | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.TestPlatform.ObjectModel` | 18.13.0 | MIT | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.TestPlatform.TestHost` | 18.13.0 | MIT | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Microsoft.Win32.Registry` | 5.0.0 | MIT | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Npgsql` | 10.0.4 | PostgreSQL | `Advansys.Data.PostgreSql` | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Service`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Api`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `RBush.Signed` | 4.0.0 | MIT | — | `Advansys.Mdms.Api`, `Advansys.Mdms.Application`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `Scalar.AspNetCore` | 3.2.1 | MIT | `Advansys.Mdms.Api` | `Advansys.Mdms.Integration.Tests` |
| `SharpZipLib` | 1.4.2 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Integration.Tests` |
| `SixLabors.Fonts` | 1.0.0 | Apache-2.0 | — | `Advansys.Mdms.Api`, `Advansys.Mdms.Application`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `SSH.NET` | 2026.0.0 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Integration.Tests` |
| `System.Configuration.ConfigurationManager` | 9.0.21 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Api`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `System.Data.Odbc` | 10.0.15 | MIT | `Advansys.Data.Odbc` | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.Mdms.Api`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `System.Diagnostics.EventLog` | 10.0.16 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Integration.Tests` |
| `System.Diagnostics.EventLog` | 9.0.21 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool` |
| `System.IdentityModel.Tokens.Jwt` | 8.16.0 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Worker` |
| `System.IdentityModel.Tokens.Jwt` | 8.19.2 | MIT | — | `Advansys.Mdms.Api`, `Advansys.Mdms.Integration.Tests` |
| `System.IO.Packaging` | 8.0.1 | MIT | — | `Advansys.Mdms.Api`, `Advansys.Mdms.Application`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `System.Security.AccessControl` | 6.0.1 | MIT | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `System.Security.Cryptography.Pkcs` | 9.0.21 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Api`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `System.Security.Cryptography.ProtectedData` | 9.0.21 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Api`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Infrastructure`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.Worker` |
| `System.ServiceProcess.ServiceController` | 10.0.16 | MIT | — | `Advansys.HesSim.Service`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Api`, `Advansys.Mdms.Integration.Tests`, `Advansys.Mdms.MockBilling`, `Advansys.Mdms.Worker` |
| `System.Threading.RateLimiting` | 9.0.21 | MIT | — | `Advansys.Data.SqlServer`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.DbTool`, `Advansys.Mdms.Integration.Tests` |
| `Testcontainers` | 4.17.0 | MIT | — | `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Integration.Tests` |
| `Testcontainers.MsSql` | 4.17.0 | MIT | `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Integration.Tests` | — |
| `Testcontainers.PostgreSql` | 4.17.0 | MIT | `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Integration.Tests` | — |
| `xunit.analyzers` | 2.4.0 | Apache-2.0 | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `xunit.runner.visualstudio` | 4.0.2 | Apache-2.0 | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` | — |
| `xunit.v3` | 4.0.4 | Apache-2.0 | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` | — |
| `xunit.v3.assert` | 4.0.4 | Apache-2.0 | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `xunit.v3.common` | 4.0.4 | Apache-2.0 | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `xunit.v3.core.mtp-v2` | 4.0.4 | Apache-2.0 | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `xunit.v3.extensibility.core` | 4.0.4 | Apache-2.0 | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `xunit.v3.mtp-v2` | 4.0.4 | Apache-2.0 | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `xunit.v3.runner.common` | 4.0.4 | Apache-2.0 | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |
| `xunit.v3.runner.inproc.console` | 4.0.4 | Apache-2.0 | — | `Advansys.Data.Odbc.Tests`, `Advansys.Data.Tests`, `Advansys.HesSim.Tests`, `Advansys.Mdms.Database.Tests`, `Advansys.Mdms.Domain.Tests`, `Advansys.Mdms.Integration.Tests` |

Notes:

- `Microsoft.Data.SqlClient.SNI.runtime` 7.1.2 refers to `LICENSE.txt`, titled "Microsoft Software License Terms —
  Microsoft.Data.SqlClient.SNI Library". It is a Microsoft licence, separate from the MIT licence of
  `Microsoft.Data.SqlClient`. **It is not an open-source licence** (no SPDX identifier; the nuspec sets
  `requireLicenseAcceptance`). Reviewed 2026-12-21 in `.github/scripts/license-review.json`; decision 4 owner decision
  pending. The package contains only Windows native files, loaded by SqlClient on Windows hosts:
  - `runtimes/win-x64/native/Microsoft.Data.SqlClient.SNI.dll` (SHA-256 `148451836c0d3d5b2076c095140fc770062b93e0969c840c33446fff6e528de1`)
  - `runtimes/win-x86/native/Microsoft.Data.SqlClient.SNI.dll` (SHA-256 `6f9bd7d9d31d6c05c4406f6388bc02a294a478223f235c0a1533ae13210502ae`)
  - `runtimes/win-arm64/native/Microsoft.Data.SqlClient.SNI.dll` (SHA-256 `fc89fcf2a619e5386e2eec9e09746803bde07afeceb43e62f0f0cf289854c3e8`)
  The licence check fails on any other non-SPDX licence that is not reviewed, and the .NET SBOM now carries the licence
  name and these file hashes for this component.
- Two versions of some Microsoft.IdentityModel packages and `System.IdentityModel.Tokens.Jwt` are resolved:
  8.19.2 for the API and 8.16.0 through Microsoft.Data.SqlClient.
- `Microsoft.ApplicationInsights` 2.23.0 is pulled in by the test SDK in test projects.
- `dotnet list Advansys.Mdms.slnx package --vulnerable --include-transitive` on 2026-12-21 reported "no vulnerable
  packages given the current sources" for every project in the solution. An earlier attempt in this work failed
  because a NuGet request timed out; the successful run is the result recorded here.

## 4. Banned libraries

MediatR, AutoMapper, Entity Framework Core, Dapper and FluentAssertions v8 are banned by the project rules.
None of them appears in the transitive package listing of the solution. Request dispatch uses the in-house
mediator in `backend/src/Advansys.Mdms.Application/Messaging/Mediator.cs` (ADR-0008). Data access uses plain
ADO.NET through `shared/src/Advansys.Data` (ADR-0002).

## 5. Database providers and commercial editions

| Item | Status in this build |
|---|---|
| PostgreSQL | Default provider. Image `postgres:16-alpine`; the local image reports `PG_VERSION=16.16`. PostgreSQL licence. |
| SQL Server | Provider module `Advansys.Data.SqlServer` with Microsoft.Data.SqlClient 7.1.2. Generated scripts in `database/generated/sqlserver`. `database/tests/sqlserver/run-smoke.sh` starts `mcr.microsoft.com/mssql/server:2022-latest` with `MSSQL_PID=Developer`. The local image reports `MSSQL_PID=developer`. **SQL Server Developer edition is approved for local smoke tests only.** The edition for any other use is undecided (Q-09). SQL Server is commercial software under Microsoft licence terms. |
| Oracle | Provider module `Advansys.Data.Oracle` exists and looks up a registered `DbProviderFactory`. **No Oracle driver package is referenced or shipped**; the module reports that no provider factory is registered. Script sets `database/generated/oracle` (interval partitioning) and `database/generated/oracle-nopartitioning`. **Oracle edition and the Partitioning option are undecided (Q-09).** dbtool does not install Oracle. Oracle partition discovery for archiving is not implemented. |
| ODBC | Provider module `Advansys.Data.Odbc` with System.Data.Odbc 10.0.15. Tests run in image `mdms-odbc-tests:local`, built from `mcr.microsoft.com/dotnet/sdk:10.0` with `unixodbc` and `odbc-postgresql`. Which ODBC driver/database pairs to certify is open (Q-13). |

## 6. Frontend (`frontend/`)

### 6.1 Direct dependencies

| Package | Version | Licence (installed package.json) | Kind | Used for |
|---|---|---|---|---|
| @fontsource/manrope | 5.3.0 | OFL-1.1 | runtime | Manrope font files bundled with the application |
| @primeuix/themes | 1.2.5 | MIT | runtime | PrimeVue theme |
| echarts | 5.6.0 | Apache-2.0 | runtime | Charts |
| pinia | 3.0.4 | MIT | runtime | Client state |
| primeicons | 7.0.0 | MIT | runtime | Icons |
| primevue | 4.5.4 | MIT | runtime | UI components |
| vue | 3.5.46 | MIT | runtime | UI framework |
| vue-echarts | 7.0.3 | MIT | runtime | ECharts wrapper |
| vue-i18n | 11.1.12 | MIT | runtime | Locales en, ar, fr, zh-Hans, es, ur |
| vue-router | 4.6.3 | MIT | runtime | Routing |
| @eslint/js | 9.39.1 | MIT | dev | Lint |
| @playwright/test | 1.57.0 | Apache-2.0 | dev | Browser tests |
| @types/node | 22.19.1 | MIT | dev | Type definitions |
| @vitejs/plugin-vue | 6.0.11 | MIT | dev | Vue plugin for Vite |
| @vitest/coverage-v8 | 3.2.4 | MIT | dev | Coverage |
| @vue/test-utils | 2.4.6 | MIT | dev | Component tests |
| @vue/tsconfig | 0.9.1 | MIT | dev | TypeScript configuration |
| eslint | 9.39.1 | MIT | dev | Lint |
| eslint-plugin-vue | 10.6.2 | MIT | dev | Vue lint rules |
| globals | 16.5.0 | MIT | dev | Lint globals |
| jsdom | 26.1.0 | MIT | dev | Test DOM |
| prettier | 3.6.2 | MIT | dev | Formatting |
| typescript | 5.9.3 | Apache-2.0 | dev | Type checking |
| typescript-eslint | 8.48.0 | MIT | dev | TypeScript lint |
| vite | 8.4.0 | MIT | dev | Build and development server |
| vitest | 3.2.4 | MIT | dev | Unit tests |
| vue-tsc | 3.3.14 | MIT | dev | Vue type checking |

### 6.2 Transitive dependencies

`frontend/package-lock.json` has 429 package entries (410 unique name/version pairs); 366 entries are marked
development-only. Licence field counts across entries: MIT 343, Apache-2.0 23, ISC 23, MPL-2.0 12,
BSD-2-Clause 10, BSD-3-Clause 9, BlueOak-1.0.0 5, MIT-0 1, OFL-1.1 1, Python-2.0 1, 0BSD 1. Every entry has a
licence field.

Packages whose licence is not MIT or ISC:

| Licence | Packages |
|---|---|
| Apache-2.0 | @ampproject/remapping 2.3.0, @eslint/config-array 0.21.2, @eslint/config-helpers 0.4.2, @eslint/core 0.17.0, @eslint/object-schema 2.1.7, @eslint/plugin-kit 0.4.1, @humanfs/core 0.19.2, @humanfs/node 0.16.8, @humanfs/types 0.15.0, @humanwhocodes/module-importer 1.0.1, @humanwhocodes/retry 0.4.3, @playwright/test 1.57.0, detect-libc 2.1.2, echarts 5.6.0 (runtime), eslint-visitor-keys 3.4.3 and 4.2.1, expect-type 1.4.0, playwright 1.57.0, playwright-core 1.57.0, typescript 5.9.3, xml-name-validator 4.0.0 and 5.0.0 |
| OFL-1.1 | @fontsource/manrope 5.3.0 (runtime) |
| MPL-2.0 | lightningcss 1.33.0 and its platform packages `lightningcss-*` 1.33.0 (development; CSS processing in the Vite build) |
| Python-2.0 | argparse 2.0.1 (development) |
| BSD-2-Clause | entities 6.0.1 and 7.0.1, eslint-scope 8.4.0, espree 10.4.0, esrecurse 4.3.0, estraverse 5.3.0, esutils 2.0.3, nth-check 2.1.1, uri-js 4.4.1, webidl-conversions 7.0.0 |
| BSD-3-Clause | esquery 1.7.0, istanbul-lib-coverage 3.2.2, istanbul-lib-report 3.0.1, istanbul-lib-source-maps 5.0.6, istanbul-reports 3.2.0, source-map-js 1.3.0, speakingurl 14.0.1, tough-cookie 5.1.2, zrender 5.6.1 (runtime, used by ECharts) |
| BlueOak-1.0.0 | jackspeak 3.4.3, minimatch 10.2.6, minipass 7.1.3, package-json-from-dist 1.0.1, path-scurry 1.11.1 |
| MIT-0 | @csstools/color-helpers 5.1.0 |
| 0BSD | tslib 2.3.0 |

`npm ls --all --parseable` in `frontend/` listed 354 lines including the project root. The only problems reported
were unmet **optional** dependencies, such as `fsevents`, `@vitest/browser`, `canvas` and platform-specific
`@esbuild/*` packages for other operating systems.

`npm run licenses` (`frontend/scripts/list-licenses.mjs`) prints the direct dependencies with the licence from each
installed `package.json`.

## 7. HES simulator control UI (`hes-simulator/control-ui/`)

Direct dependencies: @fontsource/manrope 5.3.0 (OFL-1.1), @primeuix/themes 1.2.5 (MIT), primeicons 7.0.0 (MIT),
primevue 4.5.4 (MIT), vue 3.5.46 (MIT).

Direct development dependencies: @vitejs/plugin-vue 6.0.11, @vue/test-utils 2.4.6, @vue/tsconfig 0.9.1,
jsdom 26.1.0, typescript 5.9.3 (Apache-2.0), vite 8.4.0, vitest 3.2.4, vue-tsc 3.3.14 (MIT unless noted).

`package-lock.json` has 271 package entries (265 unique name/version pairs); 238 entries are development-only.
Licence counts: MIT 228, ISC 16, MPL-2.0 12, Apache-2.0 4, BlueOak-1.0.0 4, BSD-2-Clause 3, BSD-3-Clause 2,
MIT-0 1, OFL-1.1 1. MPL-2.0 applies to lightningcss 1.33.0 and its platform packages (development).
`npm ls --all --parseable` listed 197 lines; the only problems were unmet optional dependencies.

The build output is written to the simulator's `wwwroot` and served by the simulator.

## 8. Fonts

| Font | Licence | Where used | Notes |
|---|---|---|---|
| Manrope | SIL Open Font License 1.1. The installed `frontend/node_modules/@fontsource/manrope/LICENSE` begins "Copyright 2019 The Manrope Project Authors" and states the SIL Open Font License, Version 1.1. | `frontend/src/main.ts` imports weights 400, 500, 600 and 700. `hes-simulator/control-ui/src/main.ts` imports 400, 600 and 700. The frontend build output in `frontend/dist/assets` contains Manrope font files. | Bundled locally; no font CDN. |
| Aptos | Microsoft font, distributed with Microsoft products under Microsoft licence terms. Redistribution terms were **not verified** in this build. | All Word documents generated by `tools/docs/build_word.py` (theme, styles, headers, footers), as the decision brief requires ("Aptos in documents"; Q-24 resolved 2026-12-21). | No Aptos font files were found in `C:\Windows\Fonts`, the per-user font folder or the Office font folders searched on this machine. Draft Word files that name Aptos fall back to a substitute font where Aptos is absent. |
| Helvetica Neue, Futura, Arial (named by the Advansys template) | Commercial fonts (Helvetica Neue and Futura are licensed by their foundries; Arial ships with Windows under Microsoft terms). Not open source. | Named in the styles of `AIS Template (1).docx`. The generator replaces them with Aptos in the generated documents. | Not used in the generated documents since Q-24 was resolved. Fonts are not embedded in the `.docx` files, so no font file is redistributed. |

## 9. Container images

| Image | Where referenced | Licence |
|---|---|---|
| `postgres:16-alpine` | `deploy/docker-compose.yml` service `db`; Testcontainers fixtures; load harness. Local image: PostgreSQL 16.16 | PostgreSQL licence for PostgreSQL; Alpine Linux components under their own licences (**not individually verified**) |
| `mcr.microsoft.com/dotnet/sdk:10.0` | Build stage of API, worker, mock billing, simulator and dbtool images; ODBC test image | Microsoft container image terms: **not verified here** |
| `mcr.microsoft.com/dotnet/aspnet:10.0` | Runtime stage of API, worker, mock billing, simulator and dbtool images. `deploy/docker/dbtool.Dockerfile` runs `dbtool compose-init`, which reaches PostgreSQL through Npgsql. | Microsoft container image terms: **not verified here** |
| `node:22-bookworm-slim` | Build stage of frontend image and simulator control UI | Node.js MIT; Debian components under their own licences (**not individually verified**) |
| `node:22-alpine` | Demo seed image `deploy/docker/demo-seed.Dockerfile`, which runs `deploy/docker/seed-demo.mjs`. The local image reports Node.js v22.23.1. | Node.js MIT; Alpine Linux components under their own licences (**not individually verified**) |
| `nginx:1.28-alpine` | Runtime stage of frontend image | BSD-2-Clause for nginx; Alpine components **not individually verified** |
| `quay.io/keycloak/keycloak:26.4` | Compose profile `oidc`, local OIDC testing only | Apache-2.0 for Keycloak according to the Keycloak project; image metadata **not verified here** |
| `mcr.microsoft.com/mssql/server:2022-latest` | SQL Server smoke tests and Testcontainers, Developer edition | Microsoft SQL Server licence terms; Developer edition for non-production use (Q-09) |
| `testcontainers/ryuk:0.14.0` | Testcontainers resource reaper, present locally | MIT according to Testcontainers; **not verified from image metadata** |
| `mdms-odbc-tests:local` | Built locally from `shared/tests/odbc/Dockerfile` | Combines the SDK image with Debian packages `unixodbc` and `odbc-postgresql`; licences of those packages **not verified** |

Other images present on the development machine, such as `postgres:latest`, `nginx:1.27-alpine` and
`mcr.microsoft.com/mssql/server:2025-latest`, are not referenced by this repository's deployment files.

## 10. Items not included

- OpenTelemetry is not referenced by any project.
- Oracle.ManagedDataAccess.Core is not referenced.
- No CycloneDX SBOM is generated in this repository at the time of this inventory.
