# Frontend API contract gaps

Last updated: 2026-12-16 (Phase A). Replaces the 2026-12-13 version, which said no `/api/v1/*` business
endpoints existed. That is no longer true.

## Current state

- The API exposes **92 `/api/v1` endpoints** (`backend/src/Advansys.Mdms.Api/Endpoints/Endpoints.cs`):

  | Group | Endpoints |
  |---|---|
  | Auth | 7 |
  | Master data | 20 |
  | Imports | 4 |
  | Sync | 1 |
  | Ingestion | 4 |
  | Measurements | 5 |
  | Events | 3 |
  | Commands | 5 |
  | VEE | 7 |
  | Exceptions | 5 |
  | Usage | 6 |
  | Outbox | 2 |
  | Dashboard | 1 |
  | Reports | 4 |
  | Admin | 18 |

  The OpenAPI document is served at `/openapi/v1.json` in Development (ADR-0007), and is the contract
  source for typed clients.
- The HES simulator exposes about 17 endpoints under `/api/v1/sim` (`hes-simulator/src/Advansys.HesSim.Service/Api/SimApi.cs`).
  Mock billing exposes 5 endpoints (`backend/src/Advansys.Mdms.MockBilling/Program.cs:28-60`).
- The frontend `MdmsApi` has **9 methods**. Only the 5 auth/session methods are used by screens.

## Defects in the existing client (fix in Phase C)

| Method | Client sends | Backend expects | Evidence |
|---|---|---|---|
| `reprocessImd` | `{ ids }` | `{ messages: [{ id, readDate }], reason }` | `frontend/src/shared/api/httpClient.ts:152-153`; `Application/Features/Measurements/Measurements.cs:49` |
| `listImd` | `correlationId`, `fromUtc`, `toUtc`, `commodity`, `source` | `corrId`, `from`, `to` (DateOnly); no commodity/source | `Measurements.cs:16-27` |
| `logout` | no body | `Logout(string? RefreshToken)` body | `Application/Features/Auth/Auth.cs:85` (not run; to verify) |
| (missing) `refresh` | — | `POST /auth/refresh` (rotation) | no client-side token refresh |

## Endpoints the UI needs but the backend lacks

The full list is in [ui-parity-matrix.md](ui-parity-matrix.md#backend-gaps-that-block-parity-must-be-added-in-phase-c-not-faked).
Summary: unified search, single IMD detail and history, measurement accept and reject, estimation method
choice, extra exception resolutions, business date (Q-16), manual reading upload or compose (Q-17), bulk
send/retry, meter-inventory and interface-activity reports, audit CSV, demo-seed controls.

## Still open

- Permission codes differ across the prototype (13), the backend (28, `Application/Common/Abstractions.cs:207-237`)
  and the frontend `shared/auth/permissions.ts` (19). The backend catalogue is authoritative. The matrix itself
  is PROPOSED (Q-04).
- Locale codes: UI `zh-Hans` vs the server locale value accepted by `PUT /auth/locale`. Verify in Phase C.
