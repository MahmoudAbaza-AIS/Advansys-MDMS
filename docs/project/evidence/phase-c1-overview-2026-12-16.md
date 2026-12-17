# Phase C, group 1 — Shell and Overview (2026-12-16)

Scope:
- Advansys theme
- API client and session
- Shell (badges, business date, feed pill, language switcher, user menu, dialog stack, toasts)
- Sign-in for Jwt / OIDC / None
- Dashboard
- 360° search

Reference: `/index.html` lines 482–594 and 858–869.

## Checks run

| # | Check | Command | Exit | Result |
|---|---|---|---|---|
| 1 | Backend build | `dotnet build Advansys.Mdms.slnx` | 0 | **PASS** 0 warnings |
| 2 | Integration scenarios (incl. new `Overview_search_follows_permissions_and_pii_and_dashboard_has_prototype_kpis`) | `dotnet test --project backend/tests/Advansys.Mdms.Integration.Tests` | 0 | **PASS 19 / 19** |
| 3 | Frontend type check | `npm run typecheck` | 0 | **PASS** |
| 4 | Frontend lint | `npm run lint` | 0 | **PASS** |
| 5 | Frontend unit tests | `npx vitest run` | 0 | **PASS 132 / 132** (8 files: theme contrast 101, guards 7, dashboard 5, search 5, shared 5, capabilities 5, dates 2, locale parity 2) |
| 6 | Production build | `npm run build` | 0 | **PASS**. `dist/` has 40 Manrope font files and 0 Inter / Source Serif files. Chunk-size warning (ECharts / PrimeVue) |
| 7 | Live contract check through the Vite dev proxy against the real stack (API, worker, simulator, mock billing on `mdms_e2e2_20261216`) | `scratchpad/live-overview.ps1` | 0 | **PASS 25 / 25** (§2) |
| 8 | Playwright `api-chromium` (dashboard, search, RTL screenshots for ar/ur) | `npm run test:e2e:api` | — | **BLOCKED**: Chromium build not installed (approval pending); specs written in `frontend/e2e/overview.spec.ts` |
| 9 | Browser rendering of theme / RTL | — | — | **NOT RUN** (depends on #8) |
| 10 | OIDC sign-in against Keycloak | — | — | **NOT RUN**: no Keycloak until Phase D. PKCE derivation unit-tested (RFC 7636 vector) |

## Live contract check (#7)

All 25 checks passed:
- auth config / login / me shapes match the TypeScript types; `me.timeZone` = Africa/Cairo
- dashboard keys equal the `Dashboard` type; 31 trend points
- KPIs on run-2 data: E 98.6 %, W 98.9 %, open 933 (341 errors / 592 warnings), held 185, first-pass 97.2 %, delivered (30 days) 1,805
- rule names present; 10 districts
- exception summary and backlog (`imdInError` 156) returned
- search groups; usage found by service point
- as BIL: no exceptions or IMD categories, and service-point detail without address (no `pii.view`); the dashboard is allowed (`report.view`)
- audit is paged
- refresh rotates the token, and logout revokes it
- locale `ar` is persisted
- simulator through `/sim`: status, settings save, **send 20** (new endpoint) delivered 20 messages with origin `send-now`; count 0 is rejected with 400

## Changes

| Area | Change |
|---|---|
| Theme (decision 19) | `src/shared/theme/tokens.css`: Advansys Light tokens with dark counterparts; brand royal for tabs, active navigation and primary buttons; red only for errors; semantic quality colours V/E/D/R/P; Manrope. PrimeVue switched from unstyled to an Advansys preset (`theme/primevue.ts`, layered below the app CSS). `theme-contrast.test.ts` asserts WCAG AA (≥ 4.5:1) for every text token on bg/card/hi and every chip, in light and dark |
| Branding | "Advansys MDMS" in the shell, sign-in and page title. `@fontsource/manrope` 5.3.0 replaces Inter and Source Serif 4 |
| API layer | `MdmsApi` matches the backend contracts (auth, dashboard, exception summary, backlog, search, audit). Separate `HesSimApi` (`VITE_SIM_BASE_URL`, dev proxy `/sim`). The mock is a test double that throws `not_mocked` for anything it does not implement. `npm run dev` uses the real API |
| Session (decision 22) | Refresh-token rotation with timer; logout revokes; tokens in memory only; None mode signs in via `/auth/me`; OIDC authorization code + PKCE (`features/auth/oidc.ts`) incl. refresh and RP-initiated logout; sign-in page per mode |
| Shell | Translated sidebar with backend view permissions. Previously unreachable routes added: accounts, imports, device events, remote commands, billing delivery, roles. Route permissions are derived from the sidebar, and modules show "not available for your role". Live badges for open exceptions and IMD in error (30 s). Business date = today in the display time zone (Q-16 PROPOSED). Live-feed pill (start/stop, rate; needs `ing.reprocess`). Language switcher separate from the user menu. Dialog stack (Back, Escape closes all) and PrimeVue toasts / confirm |
| Dashboard | Six prototype KPIs, 30-day electricity MWh / water m³ charts (themed ECharts), open exceptions by rule (names), HES feed panel (start/stop, rate, send 20, collect all D-1, defect % and 10 type toggles, latest messages), D-1 by district, recent activity (audit permission). Polls every minute, and every 10 s while the feed runs |
| 360° search | `GET /api/v1/search` (new): meters, SPs, accounts, exceptions, IMD, usage, messages; per-category view permissions; customer name and address only with `pii.view`. A result opens its detail dialog when registered, otherwise the filtered module list |
| Backend additions | `GlobalSearch` (Features/Search). Dashboard DTO extended (E/W D-1 %, errors / warnings, held, first-pass, deliveries, open by rule with names, districts). Backlog `ImdInError`. `MeResponse.TimeZone`. Simulator `POST /api/v1/sim/send` (1–500) |
| i18n (decision 21) | Shell, sign-in, dashboard and search messages in en / ar / fr / zh-Hans / es / ur via `scripts/i18n/*.mjs` (non-English marked `_meta.review = "needs native review"`); parity PASS |
