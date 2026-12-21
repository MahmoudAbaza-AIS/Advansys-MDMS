# UI parity matrix — `index.html` prototype vs Vue frontend

## Update 2026-12-21

The sections below record the state on 2026-12-16 and 2026-12-17. On 2026-12-21:

- No file under `frontend/src` imports `shared/static/fixtures`.
- The Downstream group (usage and billing, interfaces, reports, billing delivery) and the Administration group
  (users, roles, settings, audit log) call the real API through `MdmsApi`.
- The roles screen reads `GET /admin/roles` and `GET /admin/permissions`, and creates, edits and deletes roles.
- The imports screen lists import jobs and uploads CSV and XLSX files.
- ECharts is used on the dashboard and reports pages and in the meter, service point, measurement, IMD, exception
  and usage dialogs.
- Module screens use vue-i18n in the six bundled locales. Arabic, Urdu, French, Spanish and Simplified Chinese are
  marked `needs native review`.
- Playwright against the Compose stack passed 6/6: all 23 navigation routes loaded from the API without an error
  state or failed request; the meter, measurement, exception and usage dialogs showed ECharts canvases; every route
  was right-to-left with Arabic-script text in Arabic and Urdu.
- OIDC sign-in against local Keycloak passed in the browser.
- The traceability screen shows static requirement rows that follow `docs/project/requirements-traceability.md`.

Evidence: [release-2026-12-21.md](../project/evidence/release-2026-12-21.md).

---

Date: 2026-12-16 (Phase A baseline, revision `0b55cf6`). Specification: `/index.html` ("Nour Utilities MDMS"
prototype). It defines **behaviour and content only**; branding follows decision 19 (Advansys Light, Manrope).
Method: the source of both apps was read; nothing was clicked through in a browser. Columns:
*Wired* = calls the real backend through `MdmsApi` (Y/N). *Test* = a Vue unit or e2e test covering the
interaction.

Abbreviations:
- **EP** = `backend/src/Advansys.Mdms.Api/Endpoints/Endpoints.cs:<line>`, prefix `/api/v1`
- **SIM** = `hes-simulator/src/Advansys.HesSim.Service/Api/SimApi.cs:<line>`, prefix `/api/v1/sim`
- **BILL** = `backend/src/Advansys.Mdms.MockBilling/Program.cs:<line>`
- **fx** = `frontend/src/shared/static/fixtures.ts`
- **ih** = `index.html:<line>`
- Vue paths are relative to `frontend/src/`

## Summary

| Measure | Value | Evidence |
|---|---|---|
| Module screens calling the real API | **12 of 19** after group 3 (group 2: Dashboard, 360° search, Meters, Service points, Installations, Configurations; group 3: Ingestion, Measurements, Exceptions, VEE rules, Device events, Remote commands) + Accounts and Imports + shell | Baseline 2026-12-16 was 0 of 19 |
| `MdmsApi` methods | 9 (5 used: auth config, login, logout, me, locale) | `shared/api/MdmsApi.ts:16-26` |
| Backend endpoints available | 92 `/api/v1` endpoints (API) + ~17 simulator + 5 mock billing | EP, SIM, BILL |
| Files importing `fx` | 23 (22 views + `layouts/AppShell.vue`) | grep `static/fixtures` |
| Dialogs / toasts / confirm / Back stack | **none** | Only the drawer Escape handler exists (`layouts/AppShell.vue:85`) |
| ECharts usage | Dashboard only (2 synthetic 14-point lines) | `features/dashboard/views/DashboardView.vue:32-52` |
| i18n | 120 keys × 6 locales (parity PASS); 35 `t()` calls in 7 shell/auth files; all module views hard-coded English | `shared/i18n/locales/*.json`, grep |
| Pagination | none on any list | — |
| Branding | "Nour Utilities MDMS", Inter + Source Serif 4, red `#e3120b` (copied prototype tokens) | `AppShell.vue:172`, `main.ts:7-11`, `shared/theme/prototype.css:6-21` |

Contract defects found in the unused, already-wired methods:
- `reprocessImd` posts `{ids}`. The backend expects `{messages:[{id, readDate}], reason}` (`shared/api/httpClient.ts:152-153` vs
  `backend/src/Advansys.Mdms.Application/Features/Measurements/Measurements.cs:49`).
- `listImd` sends `correlationId/fromUtc/toUtc/commodity/source`. The backend takes `corrId/from/to` (DateOnly)
  (`Measurements.cs:16-27`).
- `logout` posts no body, but the backend binds `Logout(string? RefreshToken)` (`Auth.cs:85`). Not run; unverified.

**Parity score (interactions):** about 150 prototype interactions are listed below. Working against the real
API: **0**. Working client-side over fixtures (filters, tabs, examples, lookups): about 20. Absent or inert: the rest.

## Backend gaps that block parity (must be added in Phase C, not faked)

| Prototype behaviour | Backend today | Proposed change |
|---|---|---|
| Unified 360° search (meter, SP, account, exception, IMD, message/corr ID) | **Done 2026-12-16**: `GET /api/v1/search` (Features/Search/Search.cs) | — |
| Single IMD detail, raw payload, processing history | list only (EP:87) | `GET /ingestion/imd/{id}/{readDate}` |
| Measurement "Reject data" with reason | no resolution `REJECTED` (`Features/Vee/VeeAndExceptions.cs:108`) | add reject command + exception resolution |
| Measurement "Accept as is" outside an exception | only via exception RESOLVE ACCEPTED | measurement accept command |
| Estimation **method** choice (interp / hist / profile) | `EstimateIntervals` has no method (EP:97) | add `Method` parameter |
| Exception resolutions reject / reprocess IMD / reject at source | not in `ExceptionAction` | extend actions |
| Business date + "advance business day" | none (only `display.time_zone`) | `app_setting` + endpoint (demo/non-production only) — **Q-16** |
| Reading-file upload and "Compose message" into MDMS | none (readings arrive via `hes` landing) | route through HES simulator inject API — **Q-17** |
| IF-03 "run master data sync" (generate) | `POST /sync/master-data` needs payload (EP:80) | demo generator in simulator or UI sample payload |
| Bulk "send all" / "retry all failed" | per item (EP:140, EP:143) | bulk commands |
| Report: meter inventory, interface activity, CSV export of audit | none | report queries + `format=csv` |
| Rule-change history | not dedicated | query over rule-set versions |
| Demo seed controls (replace prototype export/import/reset) | none in API (`deploy/scripts/seed-demo.sh` exists) | admin endpoint guarded by demo mode + non-Production |

## Shell — updated 2026-12-16 (Phase C group 1)

Evidence: [phase-c1-overview-2026-12-16.md](../project/evidence/phase-c1-overview-2026-12-16.md). Browser rendering and RTL screenshots are **NOT RUN** until Playwright is unblocked.

| Interaction | ih | Vue | Wired | Backend | Test | Status |
|---|---|---|---|---|---|---|
| Brand / product name | 57-59 | `layouts/AppShell.vue` | n/a | — | Playwright spec (BLOCKED) | Done: "Advansys MDMS", Advansys tokens, Manrope |
| Global search → 360° search | 60, 993 | `AppShell.vue` | Y | GET `/search` | `search.test.ts` | Done |
| Business date | 61 | `AppShell.vue` (`todayIn(timeZone)`) | Y (time zone from `/auth/me`) | — | `shared.test.ts` | Done: today in display TZ (Q-16 PROPOSED; advance-day override comes with Settings) |
| Live-feed toggle with rate, permission-gated | 62, 957 | `AppShell.vue` + `features/hes-feed/simFeed.ts` | Y | SIM `/status`, `/start`, `/stop` | live check | Done (`ing.reprocess`, PROPOSED) |
| Role switcher (demo) → user menu + language switcher | 63 | `AppShell.vue` | Y | `/auth/me`, `/auth/locale`, `/auth/logout` | `shared.test.ts` | Done; a demo user switch is replaced by real sign-in (decision 22) |
| Sidebar groups incl. decision-required screens | 482-486 | `router/navigation.ts` | n/a | — | `guards.test.ts` | Done (accounts, imports, events, commands, billing delivery, roles now reachable) |
| Live badges (open exceptions, IMD in error) | 547-548 | `AppShell.vue` | Y | `/exceptions/summary`, `/ingestion/backlog` (`imdInError`) | live check | Done (30 s) |
| Hide modules / "not available for your role" | 487, 552 | `router/guards.ts` | Y | `/auth/me` permissions | `guards.test.ts` (7) | Done; per-button disabling applied on feed controls, more per screen in later groups |
| Mobile drawer | 53, 945 | `AppShell.vue` | n/a | — | — | Unchanged (parity) |
| Toasts / confirm | 132-137, 902 | `App.vue` (PrimeVue Toast, ConfirmDialog), `shared/ui/notify.ts` | n/a | — | dashboard test | Done |
| Dialog stack, Back, Escape closes all | 555-559, 1047 | `shared/dialogs/*` | n/a | — | `shared.test.ts` | Done (infrastructure; dialogs register per group) |

## Overview group — updated 2026-12-16

### Dashboard (`/dashboard`)

| Interaction | ih | Wired | Backend | Test | Status |
|---|---|---|---|---|---|
| Six KPIs | 585-587 | Y | GET `/dashboard?days=30` (extended) | `dashboard.test.ts`, live | Done |
| 30-day electricity MWh / water m³ charts | 579-590 | Y | same | `dashboard.test.ts` | Done (themed ECharts) |
| Open exceptions by rule (names) | 581, 591 | Y | same (`openByRule`) | live | Done |
| HES feed panel: start/stop, rate, send 20, collect all D-1, defect %, 10 type toggles, latest messages | 565-573 | Y | SIM `/start`, `/stop`, `/settings`, `/send` (new), `/backfill`, `/messages` | `dashboard.test.ts`, live | Done |
| D-1 final by district | 582, 593 | Y | same (`districtsYesterday`) | live | Done |
| Recent activity | 594 | Y | GET `/admin/audit` | `dashboard.test.ts` | Done (needs `audit.view`) |

### 360° search (`/search`)

| Interaction | ih | Wired | Backend | Test | Status |
|---|---|---|---|---|---|
| Search meters, SPs (customer only with PII), accounts, exceptions, IMD, usage, messages | 858-866 | Y | GET `/search` (new) | `search.test.ts`, IT `Overview_…`, live | Done |
| Result opens 360/detail dialog | 862-866 | Y | — | `search.test.ts` | Done via dialog registry; until a kind's dialog exists (groups 2–4) it opens the filtered module list |
| Example links | 869 | n/a | — | — | Done |

## Master data group — updated 2026-12-17 (Phase C group 2)

Evidence: [phase-c2-masterdata-2026-12-17.md](../project/evidence/phase-c2-masterdata-2026-12-17.md) (live 26/26, Vitest master data 11, IT `U03b`). Browser rendering BLOCKED.

| Screen / interaction | ih | Vue | Wired | Backend | Status |
|---|---|---|---|---|---|
| Meters list + filters (text, service, status) + D-1 data | 597-603 | `master-data/views/MetersView.vue` | Y | GET `/devices` (+`d1Status`) | Done (server paging, URL filters) |
| New / edit meter with validation | 650-659, 917-924 | `forms/MeterForm.vue` | Y | POST/PUT `/devices` | Done: unique ID/serial, config fixed after creation, Installed only via installation. ID prefix per service not enforced (Q-20) |
| Meter 360°: facts, install / remove / exchange, 30-day quality-coloured chart, components, history, recent measurements, exceptions | 623-634 | `dialogs/MeterDialog.vue` | Y | `/devices/{id}`, `/measurements/{mc}/daily`, `/measurements`, `/exceptions` | Done (measurement / exception rows open their lists until group 3 dialogs) |
| Service points list + filters (text, service, district, status), PII masked | 604-609 | `views/ServicePointsView.vue` | Y | GET `/service-points` (+status, meter, PII search) | Done |
| New / edit SP with validation | 660-667, 925-931 | `forms/ServicePointForm.vue` | Y | POST/PUT `/service-points` | Done: installed SP stays Active; tariff per service; masked users keep the stored address. Number format not enforced (Q-20) |
| SP 360°: facts, edit, install a meter, calculate usage, 40-day chart across exchanges with markers, meter on a date, history, usage, exceptions | 635-646 | `dialogs/ServicePointDialog.vue` | Y | `/installations`, `/devices`, `/daily`, `/usage`, `/exceptions` | Done ("Calculate usage" opens the Usage screen, group 4) |
| Installations list (current, ended, install, exchange) | 610-616 | `views/InstallationsView.vue` | Y | GET `/installations/search` (new) | Done |
| Which meter was at a SP on a date | 613, 997 | same | Y | GET `/installations?spNo=` | Done |
| Record install / remove / exchange with checks | 668-676, 932-942 | `forms/InstallForm.vue` | Y | POST `/installations`, `/{id}/remove`, `/exchange` | Done: date ≤ business date (client and server), same service, no overlap, removal after install, reason for remove / exchange |
| Prompt to reprocess IMD in error for the meter | 996 | same | Y | GET `/ingestion/imd-in-error` (new), POST `/ingestion/reprocess` | Done |
| Configurations: channels, UOM, interval, meter and component counts, dial maxima | 617-620 | `views/ConfigurationsView.vue` | Y | GET `/configs` (+counts) | Done |
| Accounts (decision 26) | — | `views/AccountsView.vue`, `forms/AccountForm.vue` | Y | `/accounts` | Done (now in navigation; masked without `pii.view`) |
| Imports CSV / Excel with error report (decision 26) | — | `views/ImportsView.vue` | Y | `/imports`, templates, multipart upload | Done (now in navigation) |

## Measurement data group — updated 2026-12-17 (Phase C group 3)

Evidence: [phase-c3-measurement-2026-12-17.md](../project/evidence/phase-c3-measurement-2026-12-17.md) (live 33/33, Vitest 16 new, IT `C3_…`, simulator `ManualMessageTests`). Browser rendering BLOCKED.

### Ingestion (`/ingestion`, `features/ingestion/views/IngestionView.vue`)

| Interaction | ih | Vue | Wired | Backend | Status |
|---|---|---|---|---|---|
| Four tabs (URL `?tab=`) | 679-681 | `IngestionView.vue` | Y | — | Done |
| Live feed: counts accepted / rejected / duplicate / IMD in error | 683 | same | Y | GET `/ingestion/today` (new) | Done (10 s polling) |
| Live feed: feed controls | 682 | `hes-feed/FeedPanel.vue` | Y | simulator start / stop / send / collect | Done (group 1) |
| Live feed: message log → message dialog | 685, 833-838 | `ingestion/MessageDialog.vue` | Y | `/admin/interface-messages`, `/ingestion/imd?corrId=` | Done |
| "Correct and resend" | 838 | same | Y | `/ingestion/imd/{id}/{date}` → Compose tab | Done (rebuilds the message from the landed raw values) |
| Upload file (CSV/JSON), templates, per-message result | 687-691, 912-916 | Upload tab, `composeDraft.ts` `parseUpload` | Y | simulator POST `/inject` (new, Q-17) | Done (demo/test only; disabled without the simulator) |
| Compose: meter + date + defect, editable JSON, send, result | 700-703 | Compose tab | Y | simulator GET `/compose` (new), POST `/inject` | Done |
| IMD: status counts, filters | 704-707 | IMD tab | Y | GET `/ingestion/imd` | Done |
| IMD: reprocess one / all in error | 708, 966 | IMD tab, IMD dialog | Y | GET `/ingestion/imd-in-error` (all meters), POST `/ingestion/reprocess` | Done |
| IMD dialog: facts, raw payload chart, processing history, exceptions, Reprocess | 710-715 | `ingestion/ImdDialog.vue` | Y | GET `/ingestion/imd/{id}/{date}` (new) | Done |

### Measurements (`/measurements`, `features/measurements/views/MeasurementsView.vue`)

| Interaction | ih | Vue | Wired | Backend | Status |
|---|---|---|---|---|---|
| Filters: date (default D-1), text, service, channel (main / registers / all), status incl. Missing | 724 | `MeasurementsView.vue` | Y | GET `/measurements` (+`serviceType`, `channel`, `status=MISSING`) | Done |
| Quality summary chips and V/E/D/R/P legend | 722, 725 | same | Y | counts per status | Done |
| Measurement dialog: previous / next day, channel switch | 729, 951 | `measurements/MeasurementDialog.vue` | Y | `/measurements/{mc}/{date}`, `/devices/{id}` | Done |
| Interval chart with quality colours; values with originals | 738 | same | Y | same | Done |
| Edit with mandatory reason ("Save correction") | 733, 739-740 | same | Y | POST `.../intervals` | Done |
| Estimate by chosen method (linear / historical / profile) | 733, 968 | same | Y | POST `.../estimate` (+`method`) | Done |
| Accept as is | 734, 969 | same | Y | POST `.../accept` (new; refused while values missing) | Done |
| Reject with reason ("Reject data") | 734, 970 | same | Y | POST `.../reject` (new) | Done |
| Register view: previous reading, advance, rollover note | 741-743 | same | Y | `register` + previous day | Done |
| Change history, exceptions (open the work panel) | 744 | same | Y | same | Done |

### Exceptions (`/exceptions`, `features/exceptions/views/ExceptionsView.vue`)

| Interaction | ih | Vue | Wired | Backend | Status |
|---|---|---|---|---|---|
| Filters: active / status, severity, rule, service, assigned to me, text | 751 | `ExceptionsView.vue` | Y | GET `/exceptions` (+`serviceType`, `assignedTo=me`) | Done |
| Bulk select + assign to a user | 752, 971-972 | same | Y | GET `/exceptions/assignees` (new), POST `/exceptions/assign` | Done (assignees = users holding `exc.work`) |
| Age column | 754 | same | Y | `createdAtUtc` | Done |
| Work panel: facts and links (meter, SP, IMD, measurement), rule text, day chart | 759-761 | `exceptions/ExceptionDialog.vue` | Y | GET `/exceptions/{id}` (+rule name / description, SP, IMD) | Done |
| Assign / start work | 763, 770-771 | same | Y | `/assign`, action `START` | Done |
| Resolve: accept / estimate (method) / edited / reject / reprocess IMD / reject at source / no change | 764-766, 775-782 | same | Y | action `RESOLVE` (+REJECTED, REPROCESSED, REJECTED_AT_SOURCE) | Done: "no change" hidden in the UI and refused by the API while held; note required for reject and reject at source |
| Waive warnings with reason; comment; close; reopen; history | 766-768 | same | Y | actions `WAIVE`, `COMMENT`, `CLOSE`, `REOPEN` | Done |

### VEE rules (`/vee/rule-sets`, `features/vee/views/VeeRuleSetsView.vue`)

| Interaction | ih | Vue | Wired | Backend | Status |
|---|---|---|---|---|---|
| Ordered rule table with parameters | 788 | `VeeRuleSetsView.vue` | Y | `/vee/rule-sets`, `/rules` | Done |
| Enable toggles (DEV, INST locked) with a reason | 788, 1027 | same | Y | draft → rules → activate | Done (reason asked by a browser prompt; a styled dialog is a later polish) |
| Edit form → new rule-set version with mandatory reason | 791-796, 1008-1013 | same | Y | POST `/rule-sets`, PUT `/rules`, POST `/activate` | Done |
| Test rule set on meter + date + scenario, per-rule trace, nothing saved | 797-801, 1014 | same | Y | POST `/rule-sets/{id}/test` (+`scenario`) | Done |
| Rule change history | 790 | same | Y | rule-set versions with reason, by, at | Done |

Prototype VEE semantics (reference for Phase B): rules in sequence order DEV 10, INST 20, UOM 30, CNT 40, NEG 50,
SPK 60 (factor 8), MISS 70 (maxEst 8, method interp, maxInterp 4, warnOnEst false), ZERO 80, HILO 90 (hi 4,
lo 0.15), REG 100 (rollPct 90), SUM 110 (tol 10, message-level, run by `sumCheck` ih:399-405). DEV and INST are
locked, and DEV, INST, UOM and CNT stop the chain. Error holds data; Warning passes. Estimation methods
`interp` / `hist` / `profile` (ih:406-418). Quality flags V/E/D/R/P (ih:502-503). Engine at ih:359-418.

### Decision-required measurement screens (absent from `index.html`)

| Screen | Vue | Wired | Backend | Status |
|---|---|---|---|---|
| Device events: filters, acknowledge with note | `meter-operations/views/EventsView.vue` (`/events`) | Y | GET `/events`, POST `/events/acknowledge` | Done |
| Remote commands: request, approve / reject (second person), cancel own | `meter-operations/views/CommandsView.vue` (`/commands`) | Y | `/commands` (+approve / reject / cancel) | Done (own request shows no approve button; the API refuses with `four_eyes`) |

## Downstream group

### Usage & billing (`/usage`, `features/usage/views/UsageView.vue`)

| Interaction | ih | Vue | Wired | Backend | Test | Gap |
|---|---|---|---|---|---|---|
| Calculate one SP or batch (all/E/W), period ≤ 62 days ending before business date | 807-808, 1017-1019 | `:35-61` submit with no handler | N | EP:135-137 (asynchronous via worker) | — | Inert |
| Peak window | 809 | `:66-73` default 18–22 (prototype 17–22) | N | TOU seed (`MdmsModel.cs:296-298`); no edit endpoint | — | Inert |
| Allow estimated switch | 810 | `:74-77` default false (prototype true) | N | `billing.allow_estimated` EP:168 | — | Inert |
| Simulated billing failure % | 810 | `:78-81` | N | BILL:59-60 | — | Inert |
| List + filters | 812 | `:91-100` | N | EP:138 | — | Fixture |
| Send all / retry all failed | 812 | `:101-102` no handler | N | per item EP:140, EP:143 | — | Inert; bulk missing |
| Transaction dialog: determinants, daily chart, eligibility issues | 815-821 | — | N | EP:139 | — | Missing |
| Billing payload JSON + copy; delivery log | 822-823 | — | N | EP:139, EP:142 | — | Missing |
| Send / retry; recalculate as new version | 818 | — | N | EP:140, EP:143, EP:135 | — | Missing |

### Interfaces (`/operations`, `features/operations/views/OperationsView.vue`)

| Interaction | ih | Vue | Wired | Backend | Test | Gap |
|---|---|---|---|---|---|---|
| IF-01…IF-05 cards with today's counts | 828-829 | `:41-69` | N | EP:172 | — | Fixture |
| Run master-data sync (IF-03) | 830, 978 | `:65` no handler | N | EP:80 (needs payload) | — | Inert |
| Retry failed deliveries (IF-04) | 830, 977 | `:66` no handler | N | EP:143 | — | Inert |
| Message log + filters | 831-832 | `:71-110` | N | EP:173 | — | Fixture; no pager |
| Message dialog: IMD records, rejected payload, "Correct and resend" | 833-838 | — | N | list only | — | Missing |

### Reports (`/reports`, `features/reports/views/ReportsView.vue`)

| Interaction | ih | Vue | Wired | Backend | Test | Gap |
|---|---|---|---|---|---|---|
| Data completeness | 847-848 | `:35-40` | N | EP:150 | — | Fixture |
| VEE exception summary with ageing | 849 | placeholder | N | EP:152 | — | Placeholder |
| Estimated and edited data | 850 | placeholder | N | EP:153 (close) | — | Placeholder |
| Meter inventory | 851 | placeholder | N | none | — | Placeholder; backend gap |
| Consumption by district | 852-853 | placeholder | N | EP:151 | — | Placeholder |
| Interface activity | 854 | placeholder | N | none | — | Placeholder; backend gap |
| Date / period filters; CSV export | 844, 855-856 | `:41-50` export no handler | N | `format=` on EP:150-153 | — | Export missing |

### Billing delivery monitor (decision-required)

| Screen | Vue | Wired | Backend | Gap |
|---|---|---|---|---|
| Delivery monitor | `features/billing/views/BillingDeliveryView.vue` (`/billing/delivery`, **not in nav**), StaticScreen | N | EP:142-143, BILL:57-60 | Static; not reachable |

## Administration group

| Interaction | ih | Vue | Wired | Backend | Test | Gap |
|---|---|---|---|---|---|---|
| Users list with role and active flag | 874 | `features/administration/views/UsersView.vue:26-59` | N | EP:158 | `guards.test.ts` (route only) | Fixture; controls inert |
| Add user | 875 | `UsersView.vue:61-75` no handler | N | EP:159 | — | Inert |
| Permission matrix, six roles, admin-editable + audited | 876 | `UsersView.vue:77-96`; `RolesView.vue` (`/admin/roles`, not in nav) static | N | EP:162-166 | — | Fixture; codes differ (prototype 13, backend 28, Vue `permissions.ts` 19) |
| Audit log filters (user, record type, text), before → after | 881-882 | `features/audit/views/AuditView.vue:36-81` | N | EP:174 | — | Fixture; no pager |
| Audit CSV export | 880 | `AuditView.vue:32` no handler | N | none; chain verify EP:175 has no UI | — | Missing |
| Traceability: requirement → screen, coverage | 883-891 | `features/audit/views/TraceabilityView.vue:27-62` | n/a | static | — | Content OK; "Open" links may use prototype route keys (unverified) |
| Settings: business date + advance day | 895, 987 | `features/administration/views/SettingsView.vue:31-43` static note | N | none (Q-16) | — | Missing |
| Settings: rows per page | 897 | `SettingsView.vue:55-66` not used anywhere | N | none | — | Inert |
| Settings: display time zone (default Africa/Cairo) | — | none | N | `display.time_zone` EP:167-168 | — | Missing |
| Settings: open SRS decisions | 898 | `SettingsView.vue:68-80` | n/a | — | — | OK |
| Demo seed controls (replace export/import/reset) | 896 | three inert buttons | N | none | — | Missing |

## Sign-in and language (decision-required) — updated 2026-12-16

| Item | Vue | Wired | Backend | Test | Status |
|---|---|---|---|---|---|
| Sign-in JWT | `features/auth/views/SignInView.vue` | Y | `/auth/login`, `/auth/refresh`, `/auth/logout` | `shared.test.ts`, live | Done (refresh rotation, revoke on logout; no prefilled credentials outside mock) |
| Sign-in OIDC (Keycloak default) | `features/auth/oidc.ts`, `AuthCallbackView.vue` | Y | IdP + `/auth/me` | PKCE unit test | Code done; live NOT RUN (Keycloak in Phase D) |
| Sign-in None (demo) | guard + `SignInView.vue` | Y | `/auth/me` | — | Code done; not run live (API runs Jwt) |
| Language switcher, RTL for ar/ur | `AppShell.vue`, `SignInView.vue` | Y | `/auth/locale` | parity, live (locale persisted) | Shell, sign-in, dashboard, search translated; other screens in later groups; RTL screenshots BLOCKED |
