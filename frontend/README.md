# Advansys MDMS — frontend

Vue 3 operator console for electricity and water meter data management.

**Status:** M4a first increment — shell, auth (mock JWT), six locale scaffolds, dashboard and ingestion list on synthetic data. Backend business API is not implemented yet (health only); use mock mode.

## Prerequisites

- Node.js 24+ and npm 11+ (verified on this workstation: Node 24.13.0 / npm 11.6.2)

## Commands

| Command | What it does |
|---|---|
| `npm install` | Install pinned dependencies (lockfile checked in) |
| `npm run dev` / `npm run dev:mock` | Vite dev server, **mock API** (`VITE_API_MODE=mock`) |
| `npm run dev:api` | Vite dev server, **real API** via proxy to `VITE_DEV_API_PROXY` (default `http://localhost:5237`). Fails visibly if the API is down — no silent mock fallback |
| `npm run typecheck` | `vue-tsc` strict project references |
| `npm run lint` | ESLint (flat config) |
| `npm run test` / `npm run test:unit` | Vitest unit/component tests (mock fixtures) |
| `npm run locale:parity` | Missing/extra i18n key check vs English |
| `npm run test:e2e:mock` | Playwright against mock UI (Chromium) |
| `npm run test:e2e` | Playwright (same mock projects until real-API project is enabled) |
| `npm run build` | Production build to `dist/` (`VITE_API_MODE=real`) |
| `npm run preview` | Preview the production build |
| `npm run licenses` | Print dependency licence table from installed packages |

## API modes

- **Mock (default for UI work):** deterministic fixtures behind the same typed `MdmsApi` interface. Demo accounts: `ops`, `dqa`, `bil`, `int`, `aud`, `adm` — password `Password1!` (demo only).
- **Real:** HTTP client to `/api/v1/*` (same-origin or `VITE_API_BASE_URL`). Production builds use real mode and must not fall back to mocks when the API is unavailable.
- Vite proxies `/api`, `/health`, `/openapi`, `/docs` to the .NET API during `dev:api`.

## Structure

See `src/app`, `src/router`, `src/layouts`, `src/features/*`, `src/shared/*`, `src/mocks`.

## Design notes

- Visual system matched to root `index.html` prototype: white ground, ink, red accent tab, slate/amber commodity cues, Inter body + Source Serif 4 titles (bundled via `@fontsource/*`, no CDN).
- Light theme only. Translations are scaffolds marked for native review.

## Deployment artefact

`npm run build` writes static files to `frontend/dist/`. Serving under the .NET/IIS or Compose host (base path, SPA fallback that does not swallow `/api` or health) is documented when M5 wiring lands. Deep links require SPA fallback to `index.html`.

## Related docs

- [requirements-traceability](../docs/frontend/requirements-traceability.md)
- [api-contract-gaps](../docs/frontend/api-contract-gaps.md)
- [implementation-status](../docs/frontend/implementation-status.md)
