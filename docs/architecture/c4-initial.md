# C4 model — initial (levels 1 and 2)

Status: **initial, M1a**. Levels 3–4 and sequence diagrams follow when the components exist (M1b/M3).
Source: Arch §3.1–3.2 (secondary) and the engagement brief. Only the database and data layer exist today.

## Level 1 — System context

```mermaid
C4Context
  title Advansys MDMS — system context
  Person(users, "MDMS users", "Six SRS roles: OPS, DQA, BIL, INT, AUD, ADM")
  System(mdms, "Advansys MDMS", "Meter data management for electricity and water")
  System_Ext(hessim, "HES simulator", "Test/demo only: synthetic readings, defects, events, simulated commands")
  System_Ext(hes, "Production HES", "Out of scope; would write the same hes landing schema")
  System_Ext(cis, "Master-data source (CIS / asset register)", "Pushes meters, service points, accounts")
  System_Ext(billing, "Billing system", "Receives usage and determinants. Contract undecided (Q-06); mock in test")
  System_Ext(idp, "Identity provider", "Keycloak (local reference), Entra ID or ADFS — OIDC mode only")
  Rel(users, mdms, "Uses", "HTTPS")
  Rel(hessim, mdms, "Writes landing data", "SQL, hes schema")
  Rel(hes, mdms, "Writes landing data (future)", "SQL, hes schema")
  Rel(cis, mdms, "Syncs master data", "REST")
  Rel(mdms, billing, "Delivers determinants", "REST, outbox")
  Rel(mdms, idp, "Validates tokens", "OIDC")
```

## Level 2 — Containers

```mermaid
C4Container
  title Advansys MDMS — containers
  Person(users, "MDMS users")
  System_Boundary(b, "Advansys MDMS") {
    Container(web, "Web application", "Vue 3, TypeScript, PrimeVue", "All screens; six locales, RTL (M4)")
    Container(api, "MDMS API", ".NET 10 ASP.NET Core", "REST /api/v1; auth, permissions, masking, audit (M3)")
    Container(worker, "MDMS worker", ".NET 10 worker", "Claims landing rows, VEE, usage, outbox, partitions (M3)")
    ContainerDb(db, "MDMS database", "PostgreSQL | SQL Server | Oracle", "Schemas hes (landing) and mdm")
  }
  Container_Ext(sim, "HES simulator", ".NET 10 + Vue control page", "Writes hes as mdms_hes (M2)")
  Container_Ext(mock, "Mock billing", ".NET 10 minimal API", "Idempotent receiver (M3)")
  Rel(users, web, "Uses", "HTTPS")
  Rel(web, api, "Calls", "JSON/HTTPS")
  Rel(api, db, "Reads/writes", "ADO.NET as mdms_app")
  Rel(worker, db, "Claims and writes", "ADO.NET as mdms_app")
  Rel(sim, db, "Lands readings", "ADO.NET as mdms_hes")
  Rel(worker, mock, "Delivers", "REST")
```

| Container | Code location | Status (session 1) |
|---|---|---|
| Database | `database/` | PostgreSQL install verified; SQL Server/Oracle generated, NOT RUN |
| Data layer | `shared/src/Advansys.Data*` | PostgreSQL module implemented and tested |
| API, worker, mock billing, simulator | `backend/src/*`, `hes-simulator/src/*` | Scaffold (liveness endpoint only) |
| Web application | `frontend/` | Not started |
