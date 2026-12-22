# Deployment diagram (MDMS-30)

Status: describes the deployment files in the working tree of this build on 2026-12-21:
`deploy/docker-compose.yml`, `deploy/docker-compose.isolated.yml`, `deploy/docker/*.Dockerfile`,
`deploy/nginx/default.conf.template` and `deploy/windows/*.ps1`.

Procedures are in [Startup guide](../deployment/startup-guide.md) and
[Windows Server and IIS deployment](../deployment/windows-server-iis.md). Configuration values are in
[Configuration reference](../technical/configuration-reference.md).

Publish mode of the .NET applications in both deployments: **framework-dependent**. The runtime comes from the
container base image or from the .NET 10 runtime installed on Windows Server.

## 1. Docker Compose

Compose project `advansys-mdms`. Images built from this repository use the tag `MDMS_IMAGE_TAG` (default `local`).

```mermaid
flowchart TB
    browser([User browser])
    operator([Operator / CI])

    subgraph host["Docker host"]
        subgraph net["Compose network, project advansys-mdms"]
            fe["frontend: MDMS-Web-App<br/>nginx:1.28-alpine<br/>static Vue build<br/>container port 8080<br/>host 127.0.0.1:8088"]
            api["api: MDMS-API<br/>advansys-mdms/api<br/>ASP.NET Core, .NET 10<br/>container port 8080<br/>host 127.0.0.1:5237"]
            worker["worker: MDMS-Worker<br/>advansys-mdms/worker<br/>container port 8080<br/>host 127.0.0.1:5238"]
            db[("db: MDMS-Database<br/>postgres:16-alpine<br/>schemas hes and mdm<br/>host port 55432")]
            init["db-init<br/>advansys-mdms/dbtool<br/>runs once"]
            boot["admin-bootstrap<br/>API image, runs once<br/>only when MDMS_BOOTSTRAP_ADMIN=true"]

            subgraph demo["Profile demo"]
                sim["hessim: MDMS-HES-Simulator<br/>HES simulator + control page<br/>host 127.0.0.1:5080"]
                mock["mockbilling: MDMS-Mock-Billing<br/>host 127.0.0.1:5183"]
                seed["demo-seed<br/>runs once<br/>only when MDMS_SEED_DEMO=true"]
            end

            subgraph oidc["Profile oidc, local testing"]
                kc["keycloak: MDMS-Keycloak<br/>quay.io/keycloak/keycloak:26.4<br/>host 127.0.0.1:8180"]
                kcinit["keycloak-init<br/>runs once"]
            end
        end

        volDb[("volume mdms-db-data")]
        volMock[("volume mdms-mockbilling-data")]
    end

    idp["External identity provider<br/>(Oidc mode, optional)"]
    billing["Billing system<br/>(contract proposed, Q-06)"]

    browser -->|"HTTP, web application"| fe
    browser -->|"Oidc: authorization code + PKCE"| kc
    browser -.->|"Oidc: authorization code + PKCE"| idp
    fe -->|"proxy /api, /health, /openapi, /docs"| api
    fe -->|"proxy /sim/ (demo)"| sim
    api -->|"ADO.NET, login mdms_app"| db
    worker -->|"ADO.NET, login mdms_app"| db
    sim -->|"ADO.NET, login mdms_hes, schema hes"| db
    init -->|"setup identity mdms_setup"| db
    boot -->|"login mdms_app"| db
    db --- volDb
    worker -->|"POST /api/billing/determinants"| mock
    worker -.->|"production target"| billing
    mock --- volMock
    seed -->|"REST"| api
    seed -->|"REST"| sim
    api -->|"Oidc: validate tokens using metadata"| kc
    kcinit --> kc
    operator -->|"docker compose"| net
```

Notes:

- Application host ports for the frontend, API, worker, simulator, mock billing and Keycloak are bound to
  `127.0.0.1`. The database port mapping `"${MDMS_DB_PORT:-55432}:5432"` does not name an address, so Docker
  publishes it on all host interfaces.
- `db-init` runs `dbtool compose-init`. The command checks that the generated files match the model, installs
  the generated PostgreSQL scripts when `mdm.schema_version` is absent, creates or updates the passwords of the
  runtime logins `mdms_app`, `mdms_hes` and `mdms_report`, and runs `dbtool verify`.
- The worker writes archive files to `Mdms:Worker:ArchiveDirectory`, default `archive` under the application
  directory. The Compose file defines no volume for that directory, so archive files inside the worker container
  are lost if the container is recreated. Archive files must be on persistent storage before retention is enabled
  (Q-05).
- Container logs use the `json-file` driver with `max-size: 10m` and `max-file: 3`.
- `deploy/docker-compose.isolated.yml` runs a separate copy with container `mdms-stack-db` and its own volume.
- Startup order: `db` healthy → `db-init` completed → `api` healthy → `frontend`; `worker` starts after `db-init`.

## 2. Windows Server and IIS

```mermaid
flowchart TB
    browser([User browser])
    idp["Identity provider<br/>(Oidc mode, optional)"]
    billing["Billing system<br/>(contract proposed, Q-06)"]

    subgraph ws["Windows Server 2019 / 2022 / 2025"]
        subgraph iis["IIS"]
            subgraph site1["Same origin (FrontendMode SameOrigin, default)"]
                apipool["Site MdmsApi<br/>application pool MdmsApi, No Managed Code<br/>ASP.NET Core Module V2, in-process<br/>Advansys.Mdms.Api.dll<br/>wwwroot: Vue build"]
            end
            subgraph site2["Separate site (FrontendMode SeparateSite)"]
                webpool["Site MdmsWeb<br/>static Vue build<br/>URL Rewrite + ARR proxy"]
                apipool2["API site<br/>ASP.NET Core Module V2"]
            end
        end

        subgraph svc["Windows services"]
            wsvc["AdvansysMdmsWorker<br/>Advansys.Mdms.Worker.exe"]
            apisvc["AdvansysMdmsApi<br/>alternative to IIS, -IncludeApi"]
            simsvc["AdvansysHesSim<br/>demo/test, -IncludeDemoHosts"]
            mocksvc["AdvansysMdmsMockBilling<br/>demo/test, -IncludeDemoHosts"]
        end

        dbtool["dbtool<br/>install and verify, setup identity"]
        archive[["Archive directory<br/>Mdms:Worker:ArchiveDirectory"]]
        tz["Time-zone data for Africa/Cairo<br/>checked by check-timezone.ps1 (Q-10)"]
    end

    dbsrv[("Database server<br/>PostgreSQL 16 (default), SQL Server,<br/>or Oracle (driver supplied by site)<br/>schemas hes and mdm")]

    browser -->|"HTTPS"| apipool
    browser -->|"HTTPS"| webpool
    webpool -->|"proxy /api, /health, /openapi, /docs"| apipool2
    browser -.-> idp
    apipool -->|"login mdms_app"| dbsrv
    apipool2 -->|"login mdms_app"| dbsrv
    apisvc -->|"login mdms_app"| dbsrv
    wsvc -->|"login mdms_app"| dbsrv
    simsvc -->|"login mdms_hes"| dbsrv
    dbtool -->|"mdms_setup"| dbsrv
    wsvc -->|"POST determinants"| mocksvc
    wsvc -.-> billing
    wsvc --> archive
    apipool -.->|"Oidc token validation"| idp
```

Notes:

- Services are registered by the generated `register-services.ps1` with delayed automatic start and restart on
  failure. Configuration is stored as environment variables of each service.
- The API can run as an IIS site or as the Windows service `AdvansysMdmsApi`.
- Database identities: setup owner `mdms_setup`; runtime logins `mdms_app` (role `mdm_app`), `mdms_hes`
  (role `hes_writer`) and `mdms_report` (role `mdm_reader`).
- The simulator and mock billing are demonstration and test components. The simulator refuses to start in
  Production unless `Simulator:AllowInProduction=true`.

## 3. API reference

The API publishes an OpenAPI document at `/openapi/v1.json` and the Scalar reference UI at `/docs` when
`ApiDocs:Enabled` is `true` (ADR-0007). The default is `false`; `appsettings.Development.json` and the Compose
default `MDMS_API_DOCS_ENABLED=true` enable it for development. Local development address:
`http://localhost:5237/docs`. Through the Compose frontend: `http://localhost:8088/docs`. Exposure outside
Development is open decision Q-14. The nginx configuration and the separate IIS frontend site forward `/openapi`
and `/docs` to the API.
