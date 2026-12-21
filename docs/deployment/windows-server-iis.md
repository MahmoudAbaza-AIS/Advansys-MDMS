# Windows Server and IIS deployment

This guide describes how to run Advansys MDMS on Windows Server with IIS for the API and the web application,
and with Windows services for the worker and, in demo or test environments, the HES simulator and mock billing.

Publish mode: **framework-dependent**. The published applications use the .NET 10 runtime installed on the server.
The publish scripts record this mode in `PUBLISH-MODE.txt` in the output folder.

All commands are run from the repository root unless stated otherwise. Paths such as `C:\mdms` are examples.

## 1. Prerequisites

| Component | Purpose |
|---|---|
| Windows Server 2019, 2022 or 2025 with current updates | Host operating system. Updates also carry time-zone data (section 8). |
| IIS with the **ASP.NET Core 10 Hosting Bundle** | Hosts the API through the ASP.NET Core Module V2 and installs the .NET 10 ASP.NET Core Runtime used by the Windows services. Restart IIS after installing the bundle (`net stop was /y` and `net start w3svc` from an elevated prompt). |
| IIS **URL Rewrite** module | SPA fallback for a separate static frontend site, and reverse proxy rules. |
| IIS **Application Request Routing (ARR)** | Only when a separate frontend site forwards `/api` to the API. Enable proxy in ARR server settings. |
| PostgreSQL 16, or another supported database server | MDMS database with schemas `hes` and `mdm`. |
| Node.js 22 | Only on the machine that builds the frontend and the simulator control page. The server does not need Node.js. |
| .NET SDK 10.0.300 | Only on the machine that publishes the applications. |

Install IIS features from an elevated PowerShell prompt when they are not present:

```powershell
Install-WindowsFeature Web-Server, Web-Static-Content, Web-Default-Doc, Web-Http-Errors, Web-Http-Logging, `
  Web-Request-Monitor, Web-Filtering, Web-Stat-Compression, Web-Mgmt-Console
```

URL Rewrite, ARR and the Hosting Bundle are separate downloads from Microsoft. Install the Hosting Bundle after IIS.

## 2. Publish the artifacts

```powershell
powershell -ExecutionPolicy Bypass -File deploy\windows\publish-windows.ps1
```

Options:

| Option | Effect |
|---|---|
| `-OutputPath <dir>` | Output folder. Default `artifacts\windows`, which is git-ignored. |
| `-FrontendMode SameOrigin` | Default. Copies the Vue build into `api\wwwroot`. The API serves the web application and its client-side routes from the same origin, so no reverse proxy is needed. |
| `-FrontendMode SeparateSite` | Produces `frontend\` for a separate IIS site. Its `web.config` contains the SPA fallback and reverse proxy rules to `-ApiProxyTarget`. |
| `-ApiProxyTarget http://localhost:5237` | API address used by the reverse proxy rules of the separate frontend site. |
| `-SimulatorProxyTarget http://localhost:5080` | Adds a `/sim` reverse proxy rule for the simulator control API (demo/test). |
| `-SimulatorBaseUrl /sim` | Builds the frontend with the simulator controls enabled at `/sim`. Default empty, which hides them. |
| `-SkipDemoHosts` | Does not publish the simulator and mock billing. |

Output:

```text
artifacts\windows\
  api\            Advansys.Mdms.Api.exe, Advansys.Mdms.Api.dll, web.config, wwwroot\ (SameOrigin)
  frontend\       index.html, assets\, web.config
  worker\         Advansys.Mdms.Worker.exe, web.config
  hessim\         hessim.exe, wwwroot\ (control page), web.config
  mockbilling\    Advansys.Mdms.MockBilling.exe, web.config
  dbtool\         Advansys.Mdms.DbTool.dll, database\generated\, docs\database\
  services\       register-services.ps1, unregister-services.ps1
  PUBLISH-MODE.txt
```

The generated `web.config` for the API selects the ASP.NET Core Module V2 with in-process hosting:

```xml
<aspNetCore processPath="dotnet" arguments=".\Advansys.Mdms.Api.dll" stdoutLogEnabled="false"
            stdoutLogFile=".\logs\api" hostingModel="inprocess">
  <environmentVariables>
    <environmentVariable name="ASPNETCORE_ENVIRONMENT" value="Production" />
  </environmentVariables>
</aspNetCore>
```

Copy the output to the server, for example to `C:\mdms`.

## 3. Database initialization and least-privilege identities

The database has one setup identity and three runtime identities:

| Identity | Login | Role | Used by | Privileges |
|---|---|---|---|---|
| Setup (owner) | `mdms_setup` | owns schemas `hes` and `mdm` | `dbtool init` only | Creates schemas and roles. Never used by a running application. |
| API and worker | `mdms_app` | `mdm_app` | API, worker | Application data in `mdm`; reads landing data. Cannot change `mdm.schema_version` or create tables. |
| HES / simulator | `mdms_hes` | `hes_writer` | HES simulator or a head-end | Writes landing data in `hes`. Cannot read `mdm`. |
| Reporting | `mdms_report` | `mdm_reader` | Reporting tools | Masked reporting views only. Cannot read personal data in `mdm.account` or `hes`. |

Install into an empty database with the published tool. Set the passwords in the current session; do not put them on the command line history if it can be avoided.

```powershell
$env:MDMS_APP_DB_PASSWORD = Read-Host 'mdms_app password'
$env:MDMS_HES_DB_PASSWORD = Read-Host 'mdms_hes password'
$env:MDMS_REPORT_DB_PASSWORD = Read-Host 'mdms_report password'
$setup = Read-Host 'mdms_setup password'
$cs = "Host=db-server;Port=5432;Database=mdms;Username=mdms_setup;Password='$setup'"

dotnet C:\mdms\dbtool\Advansys.Mdms.DbTool.dll check  --root C:\mdms\dbtool
dotnet C:\mdms\dbtool\Advansys.Mdms.DbTool.dll init   --root C:\mdms\dbtool --connection $cs
dotnet C:\mdms\dbtool\Advansys.Mdms.DbTool.dll verify --root C:\mdms\dbtool --connection $cs
```

`dbtool init` refuses a database that already contains an MDMS installation. For SQL Server add `--provider sqlserver`.
The source-tree equivalents are `database\scripts\init-local-postgres.ps1` and `database\scripts\init-local-postgres.sh`.

Create the first administrator after installation:

```powershell
$env:Mdms__Database__Provider = 'PostgreSql'
$env:Mdms__Database__ConnectionString = "Host=db-server;Port=5432;Database=mdms;Username=mdms_app;Password='$env:MDMS_APP_DB_PASSWORD'"
$env:MDMS_ADMIN_PASSWORD = Read-Host 'administrator password'
C:\mdms\api\Advansys.Mdms.Api.exe create-admin admin
```

The password needs at least 10 characters with upper case, lower case and a digit. Running the command again resets that administrator's password.

## 4. API on IIS

1. Create an application pool, for example `MdmsApi`, with **.NET CLR version: No Managed Code**. The ASP.NET Core runtime runs inside the module, and IIS does not load the .NET Framework CLR.
2. Set the application pool identity to a dedicated account, for example a virtual account `IIS AppPool\MdmsApi` or a domain service account. Grant it read and execute permission on `C:\mdms\api`.
3. Create the site `MdmsApi` with physical path `C:\mdms\api`, the pool `MdmsApi`, and an HTTPS binding with the server certificate. Keep HTTP only for a redirect to HTTPS.
4. Confirm that `C:\mdms\api\web.config` is the generated file and that the ASP.NET Core Module is installed:

```powershell
& "$env:windir\System32\inetsrv\appcmd.exe" list modules | Select-String AspNetCoreModuleV2
& "$env:windir\System32\inetsrv\appcmd.exe" list apppool MdmsApi /managedRuntimeVersion
```

5. Provide configuration through environment variables. For an IIS site, add them to the `environmentVariables` element of `web.config`, or to the application pool. Example entries:

```xml
<environmentVariable name="Mdms__Database__Provider" value="PostgreSql" />
<environmentVariable name="Mdms__Database__ConnectionString" value="Host=db-server;Port=5432;Database=mdms;Username=mdms_app;Password='...'" />
<environmentVariable name="Mdms__Auth__Mode" value="Jwt" />
<environmentVariable name="Mdms__Auth__SigningKey" value="..." />
```

`web.config` can be read by anyone with access to the folder. Restrict NTFS permissions on `C:\mdms\api` to administrators and the application pool identity. Alternatively place the same keys in `appsettings.Production.json` with the same restricted permissions. The signing key needs at least 32 bytes. In OIDC mode set `Mdms__Auth__Authority` and `Mdms__Auth__ClientId`; `Mdms__Auth__RequireHttpsMetadata=false` is refused in Production.

Double underscores map to configuration sections: `Mdms__Database__ConnectionString` is `Mdms:Database:ConnectionString`.

6. Keep `ASPNETCORE_ENVIRONMENT=Production`. API documentation (`/docs`, `/openapi/v1.json`) stays disabled unless `ApiDocs:Enabled=true`.
7. If start-up fails, set `stdoutLogEnabled="true"` temporarily, reproduce the failure, read `C:\mdms\api\logs\`, and set it back to `false`.

Recommended application pool settings: start mode `AlwaysRunning`, idle timeout 0, and preload enabled, so background initialization is not delayed by the first request.

## 5. Vue web application

### Same origin, served by the API (default)

With `-FrontendMode SameOrigin`, the Vue build is in `C:\mdms\api\wwwroot`. The API serves `index.html` and static files and returns `index.html` for client-side routes. Browser requests to `/api/v1` go to the same site. No URL Rewrite or ARR is required.

### Separate IIS site

1. Create application pool `MdmsWeb` with **No Managed Code**.
2. Create site `MdmsWeb` with physical path `C:\mdms\frontend`.
3. The generated `frontend\web.config` uses URL Rewrite to:
   - forward `/api`, `/health`, `/openapi` and `/docs` to the API at `-ApiProxyTarget`;
   - forward `/sim/*` to the simulator when `-SimulatorProxyTarget` was given;
   - return `index.html` for paths that are not files, so Vue Router routes such as `/dashboard` work on refresh.
4. Enable the ARR proxy: IIS Manager, server node, **Application Request Routing Cache**, **Server Proxy Settings**, **Enable proxy**.
5. Allow the forwarded server variables if URL Rewrite reports that they are locked. The generated rules rewrite to an absolute URL and do not need extra server variables.

If the frontend is served from a different origin than the API and does not use the reverse proxy, set `Mdms:Cors:Origins` on the API to the frontend origin, and build the frontend with `VITE_API_BASE_URL` set to the API address.

The production frontend build uses the real API. It does not fall back to mock data.

## 6. Worker, HES simulator and mock billing as Windows services

The hosts call `UseWindowsService`, so they integrate with the Windows Service Control Manager and use the application directory as the content root when started as a service. Console and IIS hosting are unchanged.

The generated script `C:\mdms\services\register-services.ps1` registers the services with `sc.exe`.

Prepare an environment file outside the web folders, for example `C:\mdms\config\mdms.env`, readable only by administrators:

```text
MDMS_ENVIRONMENT=Production
MDMS_DB_HOST=db-server
MDMS_DB_PORT=5432
MDMS_DB_NAME=mdms
MDMS_APP_DB_PASSWORD=...
MDMS_HES_DB_PASSWORD=...
MDMS_BILLING_BASE_URL=https://billing.example.internal
MDMS_WORKER_URL=http://127.0.0.1:5238
```

Register from an elevated prompt:

```powershell
cd C:\mdms\services
.\register-services.ps1 -EnvFile C:\mdms\config\mdms.env -Start
```

What the script does for each service:

- `sc.exe create <name> binPath= "<exe>" start= delayed-auto DisplayName= "<display>" obj= <account>`
- `sc.exe description`
- recovery: `sc.exe failure <name> reset= 86400 actions= restart/60000/restart/60000/restart/120000` and `sc.exe failureflag <name> 1`, so the service restarts after failures, including failures that are not crashes
- stores configuration in `HKLM\SYSTEM\CurrentControlSet\Services\<name>\Environment` as `REG_MULTI_SZ`
- grants the service account read and execute permission on the application folder

| Service name | Executable | Registered by default |
|---|---|---|
| `AdvansysMdmsWorker` | `worker\Advansys.Mdms.Worker.exe` | yes |
| `AdvansysMdmsApi` | `api\Advansys.Mdms.Api.exe` | only with `-IncludeApi`, as an alternative to IIS |
| `AdvansysHesSim` | `hessim\hessim.exe` | only with `-IncludeDemoHosts` |
| `AdvansysMdmsMockBilling` | `mockbilling\Advansys.Mdms.MockBilling.exe` | only with `-IncludeDemoHosts` |

Service account: the default is `NT AUTHORITY\NetworkService`. For a domain account use `-ServiceAccount 'DOMAIN\svc-mdms' -ServiceAccountPassword (Read-Host -AsSecureString)`. Give the account the **Log on as a service** right if Windows does not grant it automatically, and grant database network access only to the database server. The account does not need administrator rights.

The simulator and mock billing are for demonstration and testing. The simulator refuses to start when its environment is Production unless `Simulator:AllowInProduction=true`. The registration script starts demo hosts with `ASPNETCORE_ENVIRONMENT=Development`; do not point them at production data. Demo seeding (`deploy/scripts/seed-demo.sh`) creates synthetic users and meters and must not run against production.

Configuration can also be placed in `appsettings.Production.json` beside each executable. Environment variables override values from appsettings files.

Remove the services with `.\unregister-services.ps1`. It leaves files and data in place.

Equivalent manual commands for the worker:

```powershell
sc.exe create AdvansysMdmsWorker binPath= "C:\mdms\worker\Advansys.Mdms.Worker.exe" start= delayed-auto DisplayName= "Advansys MDMS Worker" obj= "NT AUTHORITY\NetworkService"
sc.exe failure AdvansysMdmsWorker reset= 86400 actions= restart/60000/restart/60000/restart/120000
sc.exe failureflag AdvansysMdmsWorker 1
sc.exe start AdvansysMdmsWorker
```

## 7. Health checks

| Component | Liveness | Readiness |
|---|---|---|
| API | `GET /health/live` | `GET /health/ready`: 200 when the database answers, 503 otherwise |
| Worker | `GET http://127.0.0.1:5238/health/live` | `GET http://127.0.0.1:5238/health/ready`: database status and loop heartbeats |
| HES simulator | `GET http://127.0.0.1:5080/health/live` | `GET http://127.0.0.1:5080/health/ready` |
| Mock billing | `GET http://127.0.0.1:5183/health/live` | |
| Web application | `GET /` returns `index.html` | |
| Database | `dbtool verify` | |

```powershell
Invoke-WebRequest https://mdms.example.internal/health/live -UseBasicParsing
Invoke-WebRequest https://mdms.example.internal/health/ready -UseBasicParsing
Invoke-WebRequest http://127.0.0.1:5238/health/ready -UseBasicParsing
Get-Service AdvansysMdmsWorker
```

Through the same-origin site, `/health/live` and `/health/ready` reach the API. IIS Application Initialization can request `/health/live` to warm the site. Monitoring can poll `/health/ready`.

Service logs go to the Windows Event Log under the source names configured by the Windows service integration, and console output is available when a host is started from a command prompt.

## 8. Time-zone data for Africa/Cairo (Q-10)

Timestamps are stored in UTC. Local business dates use the configured zone, default `Africa/Cairo`. Egypt reinstated daylight saving in 2023, so the host needs time-zone data that includes those rules.

```powershell
powershell -ExecutionPolicy Bypass -File deploy\windows\check-timezone.ps1
```

The check resolves `Africa/Cairo` (on Windows through `Egypt Standard Time` when needed) and verifies that 2026-04-24 has 23 hours and 2026-10-29 has 25 hours. A failure means the operating system time-zone updates are missing. Run the domain unit tests on the target as an additional check:

```powershell
dotnet test --project backend/tests/Advansys.Mdms.Domain.Tests
```

## 9. Upgrade notes

- Back up the database before every upgrade and confirm that the backup can be restored.
- Stop the worker service and the IIS site or API service before replacing files, so no process writes during the change.
- Replace the published folders with the new output. Keep configuration files and environment variables.
- Schema upgrades of an existing database are an open decision (Q-21). `dbtool init` installs only into an empty database and refuses an existing installation. Until versioned upgrade scripts exist, compare `mdm.schema_version` with the model version of the release, and do not apply hand-edited SQL to generated objects.
- Run `dbtool verify` after the upgrade.
- Start the API, then the worker, and check the health endpoints.
- To roll back, restore the previous published folders and, if the schema changed, the database backup.

## 10. Verification status

Record the result of each check for the target server. If IIS is not installed on the machine used for verification, the IIS runtime check is **NOT RUN**, and the published artifacts are checked instead: files present, `web.config` well formed, executables start as console processes, and health endpoints respond.

Verification on the development machine on 2026-12-20:

| Check | Result |
|---|---|
| `deploy/windows/publish-windows.ps1` | **PASS**. Output in `artifacts/windows/{api,worker,hessim,mockbilling,dbtool,frontend,services}`. `PUBLISH-MODE.txt` records framework-dependent publication, Release configuration, SDK 10.0.300 |
| API started as a console process | **PASS**. `/health/live` and `/health/ready` returned 200, and the API root served the frontend HTML |
| Worker started as a console process | **PASS**. `/health/ready` returned 200 |
| Mock billing started as a console process | **PASS**. `/health/live` returned 200 |
| `web.config` for the API and for the frontend site | **PASS**. Both files parsed as XML |
| `deploy/windows/check-timezone.ps1` for Africa/Cairo | **PASS** |
| API hosted by IIS | **NOT RUN**. IIS is not installed on this machine (`w3wp.exe` is absent) |
| Worker, simulator and mock billing registered as Windows services | **NOT RUN**. The generated service scripts were not executed, because registering services changes the machine configuration |
