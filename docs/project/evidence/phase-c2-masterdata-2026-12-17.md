# Phase C, group 2 — Master data (2026-12-17)

Scope:
- Meters list and 360° dialog
- Service points list and 360° dialog
- Installations (list, lookup, install / remove / exchange)
- Configurations, accounts, imports
- New / edit forms

Reference: `/index.html` lines 597–676 and 917–942.

## Checks run

| # | Check | Command | Exit | Result |
|---|---|---|---|---|
| 1 | Backend build | `dotnet build Advansys.Mdms.slnx` | 0 | **PASS** 0 warnings |
| 2 | Integration scenarios (incl. new `U03b_prototype_master_data_rules_and_reprocess_after_install`) | `dotnet test --project backend/tests/Advansys.Mdms.Integration.Tests` | 0 | **PASS 20 / 20**. First run 19/20: the test asked OPS for `imd-in-error`, which needs `ing.view` (test fixed to use INT; no product change) |
| 3 | Frontend type check / lint / build | `npm run typecheck`, `npm run lint`, `npm run build` | 0 / 0 / 0 | **PASS** |
| 4 | Frontend unit tests | `npx vitest run` | 0 | **PASS 143 / 143** (9 files; master data 11 new) |
| 5 | Live check through the Vite dev proxy against the real stack (`mdms_e2e2_20261216`) | `scratchpad/live-masterdata.ps1` | 0 | **PASS 26 / 26** (§2) |
| 6 | Playwright / browser rendering | — | — | **BLOCKED** (browser install pending) |

Environment note: free memory was about 0.4 GB. One API readiness probe returned 503 once and then Ready; the host was
slow, not failing. A wait loop of mine hung on that probe and was stopped.

## Live check (#5)

All 26 checks passed:
- lookups
- configurations with counts (ELEC-1P 903 meters / 2,709 components, ELEC-3P 499 / 1,497, WATER 600 / 1,200)
- device list with `d1Status` (Missing for D-1 2026-12-16; the back-fill ended on 12-15, so this is correct)
- SP list: customer visible for admin; masked for BIL; status / service filters; found by current meter
- installation search current / ended
- create meter; INSTALLED refused (400, field `status`)
- meter detail with 3 channels; configuration change refused
- create SP
- install in the future refused (field `effectiveFromUtc`); install; SP becomes ACTIVE with its meter
- installed SP cannot go INACTIVE; an edit without address keeps the stored address
- `imd-in-error` (INT)
- removal in the future refused
- exchange keeps history (2 events, replaced meter recorded)
- daily values with `editedCount` / `rejectedCount` (seeded meter EM100001: 8 days)
- CSV template download
- multipart import with one good and one bad row (PARTIAL, error on `meter_no`); import history
- accounts masked for BIL

## Changes

| Area | Change |
|---|---|
| Backend rules (prototype checks) | Installation and removal dates cannot be in the future. A new meter cannot be created INSTALLED / REMOVED (status follows installations). An installed SP must stay ACTIVE. An SP edit without address (masked users) keeps the stored address and coordinates |
| Backend queries | `GET /installations/search` (paged; state current/ended, event type, text). `GET /ingestion/imd-in-error?meterNo=`. SP list: status filter, text matches the current meter, plus customer / address with `pii.view`, and masked `customerName`. Device list: `d1Status`. Configs: `meterCount`, `componentCount`. Daily: `editedCount`, `rejectedCount` |
| Frontend API | 26 typed methods (master data, daily, measurement search, exceptions, usage, reprocess); multipart upload and file download. The error parser now reads the API's `[{field, code, message}]` list (field errors had been lost) |
| Screens | Meters, Service points, Installations, Configurations, Accounts, Imports on the real API (server paging, URL-synced filters, translated statuses) |
| Dialogs | Meter 360°: facts, edit / install / remove / exchange by permission, 30-day chart coloured by worst quality (V/E/D/R/P/no data), channels, installation history, recent measurements, exceptions. Service point 360°: facts with masking, edit / install / calculate usage, 40-day chart across exchanges with markers, "meter on a given date", history, usage, exceptions |
| Forms | Meter, service point, account, installation (install / remove / exchange; date ≤ business date in the display time zone; reason required for remove / exchange). Afterwards the meter's messages in error are offered for reprocessing (needs `ing.reprocess`, otherwise an info toast) |
| i18n | Master data messages in 6 locales (non-English need native review); parity PASS |

## Not done in this group

- Meter / SP number formats (prototype EM/WM + 6 digits, SP-E-nnnnn) are not enforced: utility numbering is unknown (Q-20).
- Measurement, exception and usage rows in the 360° dialogs open their module lists until those dialogs land (groups 3–4).
