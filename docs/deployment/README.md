# Deployment guides

Index of the deployment documentation for Advansys MDMS in this build.

| Document | Contents |
|---|---|
| [Startup guide](startup-guide.md) | Prerequisites, `deploy/.env`, starting with Docker Compose, database initialisation, local processes, administrator and demo users, health checks, build and test, release archive |
| [Windows Server and IIS deployment](windows-server-iis.md) | Publishing, database identities, API on IIS, Vue web application, Windows services, health checks, time-zone data (Q-10), upgrade notes |
| [Identity providers](identity-providers.md) | OIDC settings and a test script for Keycloak, Microsoft Entra ID and AD FS (MDMS-22) |
| [Deployment diagram](../architecture/deployment.md) | Diagrams of the Compose stack and the Windows Server/IIS deployment |
| [Configuration reference](../technical/configuration-reference.md) | Every setting: name, type, default, required conditions, precedence, secret handling and example (MDMS-31) |
| [Technology inventory](../technical/technology-inventory.md) | Packages, versions, licences, images, fonts and tools (MDMS-32) |
| [Sizing model](../technical/sizing-model.md) | Design estimates for 1,000,000+ meters and measured benchmark results (MDMS-12) |
| [Local run and publish pack](../ADV-MDMS-Local-Run-and-Publish-Pack.md) | Earlier local-run record and publishing checklist |
| [Release evidence, 2026-12-21](../project/evidence/release-2026-12-21.md) | Results of the Compose stack, browser tests, OIDC, Windows publish and release archive checks |

## Clean-state smoke test

`deploy/scripts/compose-smoke.sh <env-file> [project] [override ...]` builds every image from its Dockerfile, starts the
`demo` profile, waits for the demo seed, checks every health endpoint and the seeded rows, then runs `docker compose
down -v` for that project only. CI runs it in the job `compose-stack` on a fresh runner (`MDMS_SEED_DEMO=true`,
`MDMS_BOOTSTRAP_ADMIN=true`). With `NO_BUILD=1` it starts images that already exist (for example from the offline
build below) and never pulls; `KEEP_STACK=1` leaves the stack running for inspection.

## Building the Compose images without registry access

The Dockerfiles in `deploy/docker` download build and runtime images from public registries. When registry access is
unavailable, `deploy/scripts/build-images-offline.ps1` publishes the .NET hosts on the machine, builds the frontend and
the simulator control page, and packages that output into images built from base images already present locally, with
`--pull=false` and `--network=none`. The images use the names that `deploy/docker-compose.yml` expects and carry the
label `com.advansys.mdms.image-build="host-publish (offline local verification)"`. Start the stack afterwards with
`--no-build --pull never`.

On 2026-12-21 the offline build used `nginx:1.27-alpine` for the frontend. The frontend container of the verified
Compose stack reported nginx 1.27.5. Later the same day, `docker build -f deploy/docker/frontend.Dockerfile` produced
`advansys-mdms/frontend:local` from `nginx:1.28-alpine`, and that image reported nginx 1.28.3. Both images include
`deploy/docker/frontend-listen.sh`, and `nginx -t` passed for the image built from the Dockerfile with
`MDMS_WEB_PORT=8088`. The isolated Compose stack was later recreated from the images built by the Dockerfiles; its frontend container reports nginx 1.28.3.

## API reference

OpenAPI document: `/openapi/v1.json`. Scalar reference UI: `/docs`. Both are served only when `ApiDocs:Enabled`
is `true` (ADR-0007). Exposure outside Development is open (Q-14).

## Open decisions affecting deployment

- Q-02: Advansys Word template.
- Q-05: retention periods. Retention policies are disabled; partition dropping is off by default.
- Q-09: Oracle edition and Partitioning option; SQL Server edition beyond local tests.
- Q-10: time-zone data on target hosts.
- Q-14: API documentation outside Development.
- Q-21: upgrade of an existing database.
