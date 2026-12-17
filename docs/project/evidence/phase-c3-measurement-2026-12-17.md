# Phase C, group 3 — Measurement data (2026-12-17)

Scope:
- Ingestion: live feed, upload file, compose message, IMD list; IMD and interface-message dialogs
- Measurements list and measurement editor
- Exceptions queue and exception work panel
- VEE rules: toggles, versioned edits, rule tester, history
- Device events and remote commands (decision 18/24; not in `index.html`)

Reference: `/index.html` lines 679–801, 833–838, 912–916, 951–972 and 1008–1027.

## Checks run

| # | Check | Command | Exit | Result |
|---|---|---|---|---|
| 1 | Backend build | `dotnet build Advansys.Mdms.slnx` | 0 | **PASS** 0 warnings |
| 2 | Schema drift gate (new resolution codes REJECTED, REJECTED_AT_SOURCE) | `dbtool check` | 0 | **PASS** |
| 3 | Database suite (Testcontainers PostgreSQL) | `dotnet test --project database/tests/Advansys.Mdms.Database.Tests` | 0 | **PASS 37 / 37** |
| 4 | Domain unit tests | `dotnet test --project backend/tests/Advansys.Mdms.Domain.Tests` | 0 | **PASS 61 / 61** |
| 5 | Integration scenarios (`C3_accept_reject_method_estimation_missing_list_imd_detail_resolutions_and_scenario_trial`, extended with assignees and the reject-at-source note rule) | `dotnet test --project backend/tests/Advansys.Mdms.Integration.Tests` | 0 | **PASS 21 / 21** |
| 6 | HES simulator tests (incl. `ManualMessageTests`, 10, for `/inject` and `/compose`) | `dotnet test --project hes-simulator/tests/Advansys.HesSim.Tests` | 0 | **PASS 50 / 50** |
| 7 | Frontend type check / lint / build | `npm run typecheck`, `npm run lint`, `npm run build` | 0 / 0 / 0 | **PASS** |
| 8 | Frontend unit tests | `npx vitest run` | 0 | **PASS 159 / 159** (10 files; 16 new in `features/measurements/measurement-data.test.ts`) |
| 9 | Live check through the Vite dev proxy against the real stack (`mdms_e2e2_20261216`) | `scratchpad/live-measurement.ps1` | 0 | **PASS 33 / 33** on the third run (§2) |
| 10 | Playwright / browser rendering and RTL screenshots | — | — | **BLOCKED** (browser install still awaiting approval) |

## Live check (#9)

Run 1 gave 27 PASS / 5 FAIL. What each failure was:

| Failure | Cause | Fix |
|---|---|---|
| D-1 summary was empty | The feed was stopped overnight, so 2026-12-16 had not been delivered (MISSING = 2,002 confirmed the Missing query works) | Script uses D-2, the last fully delivered day. No product change |
| "Accept refused while values missing" was accepted | Script error. The chosen day had 96 values, all quality P (held, not missing); accepting it is correct | Script now picks a held day with null values for the refusal and estimation, and a complete held day for accept |
| Estimate returned 409 | It followed the accept on the same day, so the version had moved on | Same script fix |
| Bulk assign: "mine" stayed 0 | Script sent `assignTo`; the API takes `username` (the UI client already sends `username`) | Script fixed |
| **Reject day returned 500** | **Schema drift in the live test database.** It was installed before this group added REJECTED / REJECTED_AT_SOURCE, so `ck_vee_exception_reso_4efddf60` refused them. Fresh installs (Database and Integration suites) were not affected | Local test database only: the constraint was dropped and re-added exactly as in `database/generated/postgresql/02_tables.sql:1198`, in one transaction, as the setup identity. No generated file was edited. A comparison of all 74 `IN (...)` check constraints found no other drift. The missing upgrade path is logged as **Q-21** |

Run 3, all 33 passed:
- **Ingestion:**
  - Today's counters and the interface-message log (18,478 messages).
  - IMD list with status counts: VALID 42,867, HELD 224, FAILED 368, DUPLICATE 566.
  - IMD detail; IMD in error across all meters (156).
- **Simulator via the `/sim` proxy:**
  - Compose with the Spike defect for EM100001 on 2026-12-15 (3 channels), then inject: Sent.
  - An invalid upload row was rejected with "E_AI: non-numeric interval value".
  - The composed message was landed and processed by the worker: E_AI VALID; the register and reactive channels were DUPLICATE, as expected because the same day was already delivered.
- **Measurements:**
  - D-2 summary: total 1,974; FINAL 1,967; PENDING 7; MISSING 28.
  - Accept was refused with `still_missing` on a day with null values.
  - HIST estimation finalised that day (21 estimated, 0 null).
  - Accept as is finalised a complete held day and resolved its exceptions.
  - Reject turned every interval to R and set the day to REJECTED.
- **Exceptions:**
  - Active queue: 934.
  - Assignees are the users holding `exc.work` (admin, dqa; not bil).
  - Bulk assign, then "assigned to me".
  - Detail shows the rule name and the IMD and service-point links.
  - "No change needed" was refused with 409 `data_held` while the day was held.
  - "Reject at source" without a note was refused with 400.
- **VEE:**
  - Active set is in the prototype order DEV…SUM, with DEV locked.
  - Scenario trials (none persisted): spike → FINAL, 1 estimated, SPK finding; longgap → PENDING, MISS finding; uom → REJECTED, UOM finding.
  - A versioned change with a reason went draft → rules → activate. The values were unchanged, so behaviour did not change.
- **Events and commands:**
  - Acknowledged 1 of 368 new events.
  - OPS requested DISCONNECT (PENDING_APPROVAL); admin approved it (APPROVED).
  - Approving one's own request was refused with 409 `four_eyes`; the requester could cancel it.

The live run changed this test database: rule set v2 activated (same values), several days estimated, accepted or rejected, one event acknowledged, two commands created. No data was deleted.

## What changed

**Backend** (Clean Architecture, mediator, audit):
- `Measurements.cs`:
  - Accept / reject day.
  - Estimation with a method.
  - Status filter Missing; service and channel filters.
  - IMD detail; today's counters; IMD in error for all meters.
- `VeeAndExceptions.cs`:
  - Resolutions REJECTED, REPROCESSED, REJECTED_AT_SOURCE ("no change" refused while held).
  - Assignee list.
  - "Assigned to me" and service filters.
  - Rule text and links in the exception DTO.
  - Scenario trials.
- Simulator `ManualMessages.cs`: `POST /inject` and `GET /compose` (Q-17).
- Model: two resolution codes (regenerated).

**Frontend:**
- `features/ingestion/*`
- `features/measurements/*`
- `features/exceptions/*`
- `features/vee/views/VeeRuleSetsView.vue`
- `features/meter-operations/views/{Events,Commands}View.vue`
- Dialogs registered in `features/measurements/register.ts`
- Messages in 6 locales (`scripts/i18n/measurement.mjs`; non-English needs native review)

No screen in this group imports fixtures. 8 files outside this group still do (groups 4–5).

## Not done / open

- Browser rendering and RTL screenshots: **BLOCKED** (Playwright browser install).
- Rule toggles ask for the reason through the browser prompt. A styled dialog would match the prototype better; the behaviour (mandatory reason, new version) is the same.
- Q-21: existing databases have no upgrade path when the model changes (see open decisions).
