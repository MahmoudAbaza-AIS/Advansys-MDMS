# Frontend implementation status

Last updated: 2026-12-13 (frontend session 1). **2026-12-16 note:** the backend API now exists (92 endpoints), so "Real API integration — BLOCKED" no longer applies; screens are simply not wired. Current parity: [ui-parity-matrix.md](ui-parity-matrix.md); current check results: [baseline-2026-12-16](../project/evidence/baseline-2026-12-16.md). The "Advansys Light tokens" row below is incorrect: the shipped theme is the prototype palette (red accent, Inter + Source Serif 4).

## Modes

| Mode | How | Behaviour |
|---|---|---|
| Mock API (default for UI work) | `npm run dev` / `dev:mock` → mode `mock` | Deterministic fixtures behind typed `MdmsApi`; no backend required |
| Real API | `npm run dev:api` → mode `api` | Calls local API via Vite proxy; **fails visibly** if unavailable (no mock fallback) |
| Production build | `npm run build` | `VITE_API_MODE=real`; never silent-fallback to mocks |

## Session 1 deliverables

| Area | Status | Evidence |
|---|---|---|
| Vite + Vue 3 + TS strict + Pinia + Router + PrimeVue + vue-i18n + ECharts | done | `frontend/` |
| Advansys Light tokens, app shell, RTL-ready locales (6) | done | theme + i18n scaffolds (native review pending) |
| Typed API boundary + mock adapter + permission utility + guards | done | `shared/api`, `shared/auth`, router |
| Dashboard (synthetic) | done (mock) | `/dashboard` |
| Ingestion list (filters, empty/error/recovery) | done (mock) | `/ingestion` |
| Sign-in / profile / forbidden / not-found | partial | mock JWT demo accounts |
| Other mission routes | placeholders only | labelled not-integrated |
| Unit tests (guards, RTL/locale parity, list error path, capabilities) | done | Vitest 15 passed |
| Playwright UAT | NOT RUN (smoke scaffold present) | `e2e/smoke.spec.ts` |
| Real API integration | BLOCKED | API has `/health/live` only |
| HES simulator UI | not started | host scaffold only |
| Manrope font asset | missing | CSS lists Manrope then fallbacks; no CDN |

## Verification log (this implementation only)

Environment: Windows 11, Node 24.13.0, npm 11.6.2.

| # | Check | Command | Env | Exit | Result |
|---|---|---|---|---|---|
| 1 | Typecheck | `npm run typecheck` | mock tooling | 0 | **PASS** |
| 2 | Unit tests | `npm run test` | mock | 0 | **PASS** — 15 / 15 |
| 3 | Locale parity | `npm run locale:parity` | — | 0 | **PASS** |
| 4 | Lint | `npm run lint` | — | 0 | **PASS** (0 errors after style-rule trim) |
| 5 | Production build | `npm run build` | `VITE_API_MODE=real` | 0 | **PASS** — `frontend/dist/` |
| 6 | Playwright Chromium install | `npx playwright install chromium` | — | 1 | **BLOCKED** — browser download timed out / CDN errors on this network |
| 7 | Playwright mock smoke | `npm run test:e2e:mock` | mock UI | — | **NOT RUN** (depends on #6) |
| 8 | Real API E2E | — | real | — | **BLOCKED** — no `/api/v1` yet |

## Next slice

Dashboard → ingestion → measurement day → held exception + resolution (loading/empty/error/permission/history) before expanding master data. Wire verified OpenAPI types when M3 ships.
