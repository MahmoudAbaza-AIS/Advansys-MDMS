# Frontend API contract gaps

Last updated: 2026-12-13 (frontend session 1).

## Verified in this build

| Endpoint | Evidence | Notes |
|---|---|---|
| `GET /health/live` | `backend/src/Advansys.Mdms.Api/Program.cs`; status.md check 18 | Returns plain text Healthy/Degraded/Unhealthy. No business API. |
| `GET /openapi/v1.json`, `GET /docs` | Development only when `ApiDocs:Enabled` | Scaffold OpenAPI documents health only. |

**No `/api/v1/*` business endpoints exist in this repository yet.** Frontend mock mode is required for UI work until M3.

## Candidate contract (prior build — not agreed for this build)

Source: `reference/prior-build/.../api-reference.md` (91 endpoints). Used only as a **candidate** shape for typed mocks and gap tracking. Must be re-verified when M3 OpenAPI ships.

### Auth / session — missing verification

| Gap | Detail |
|---|---|
| Auth mode discovery | Candidate `GET /api/v1/auth/config` response shape (mode Jwt/Oidc/None, OIDC client/authority, demo flags) not present in this API |
| Token storage | Prior tech doc: access JWT in memory; refresh hashed server-side. Not implemented here — mock keeps access token in memory only |
| Refresh / logout | Candidate POST refresh/logout; concurrency/dedup rules unverified |
| Locale codes | Prior locale API exists; mapping to UI `en`, `ar`, `fr`, `zh-Hans`, `es`, `ur` vs any server codes **unconfirmed** |
| Problem details | Candidate RFC 9457 with stable `code`; field-error schema unconfirmed in this build |

### Dashboard / ingestion (session 1 consumers)

| Gap | Detail |
|---|---|
| `GET /api/v1/dashboard` | DTO fields for fleet split, completeness, exceptions, backlog, 14-day trend, consumption, attention, billing 30-day — **unconfirmed** |
| Dashboard refresh cadence | User Guide: every minute; whether server supports ETag/conditional or push — **unconfirmed** |
| `GET /api/v1/ingestion/imd` | Query params (`page`, `size`, `q`, status, meter, commodity, source, correlation, time range) and result DTO — **unconfirmed** |
| `GET /api/v1/ingestion/backlog` | Shape of landing vs channel-day counts — **unconfirmed** |
| `POST /api/v1/ingestion/reprocess` | Request body (ids), eligibility rules, accepted/ineligible response — **unconfirmed** |
| Opaque IDs | Prior paths use `{id:long}` / `{mcId:long}`; whether IDs exceed JS safe integer — **unconfirmed**; UI treats IDs as **string** |

### Permissions

| Gap | Detail |
|---|---|
| Effective permissions | Candidate `GET /auth/me` must return permission codes; role names alone are insufficient (admin-editable roles) |
| `pii.view` grants | Seed PROPOSED matrix grants `pii.view` only to ADM; User Guide implies broader PII visibility — **Q-04** |
| Prototype codes | Prototype `ing.run`, `pii`, `admin`, `audit` are **not** seed codes — discarded |

### Other modules (blocked on M3)

All remaining candidate endpoints (master data, measurements, exceptions, VEE, events/commands, usage/outbox, reports, admin, audit) — **unverified**. Do not invent production contracts.

### HES simulator API

Candidate from HES Guide §8 (`/status`, `/start`, `/stop`, `/settings`, `/backfill`, `/scenarios`, …). This build's `hes-simulator` host is scaffold-only — **unverified**. Separate UI base URL required.

## Frontend handling until verified

- Single typed `MdmsApi` interface; `mock` adapter implements deterministic fixtures; `http` adapter calls configured base URL.
- Production builds: `VITE_API_MODE=real` (or unset mock); **no silent mock fallback** when API fails.
- Documented Vite proxy for `/api` and `/health` → local API when developing against a real host.
