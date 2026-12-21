# Advansys MDMS — Local run and publish document

| Field | Value |
|---|---|
| Document ID | ADV-MDMS-PUB-001 |
| Version | 1.0, 2026-12-21 (first issue on the Advansys template; replaces the 2026-12-13 draft) |
| Addressed to | Mahmoud Abbas (requester) |
| Prepared by | Mahmoud Abaza |
| Build | Revision `4bb4c4b` plus uncommitted changes; release archive `Advansys-MDMS-0.1.0-4bb4c4b90e65.zip` |
| Evidence | [project/evidence/release-2026-12-21.md](project/evidence/release-2026-12-21.md) and the evidence files it links |
| Classification | Advansys Confidential |

## 1. Summary

Your request was to run the MDMS solution shared from Claude on a local machine, check it against the 32
architecture decisions in your email, and prepare a publish document. This document reports the result.

| Question | Answer |
|---|---|
| Does the solution run locally? | **Yes.** On 2026-12-21 the full Docker Compose stack ran and every service reported healthy: database, API, worker, frontend, HES simulator, mock billing and Keycloak. A demo of 2,000 meters flowed from the simulator through validation (VEE), usage calculation and delivery to mock billing. |
| Do the tests pass? | **Yes.** Every automated suite passed: backend, database, simulator, frontend and browser. Two exceptions are recorded in section 4: the Oracle runtime is blocked by the open-source-only rule, and the bundled Playwright browser could not be downloaded, so the browser tests used the installed Chrome. |
| How many of the 32 decisions are met? | **14 met, 18 partly met, 0 not met.** On 2026-12-16 the count was 9 met, 18 partly met and 5 not met. Section 5 lists each decision with its evidence. |
| Does the frontend match the `index.html` prototype? | **Yes for function.** All 23 navigation routes load real data from the API, with no test or fixture data. Section 6. |
| Is there a release package? | **Yes, as a candidate.** Version 0.1.0 is a ZIP with a manifest and checksums, and it passed a clean-extract build and test. It was built from uncommitted changes, so it should be rebuilt after the commit. Section 3. |
| Is it ready for production? | **No.** A production release waits on six owner decisions (section 9) and on checks that need other environments: IIS on Windows Server, a GitHub Actions run, a test with 1,000,000 meters, and native-language review. |

The Claude share claimed a finished 1.0.0. This document claims only what was run on this machine and recorded
in the evidence files. A result is **PASS**, **FAIL**, **BLOCKED** or **NOT RUN**.

## 2. Scope and method

- The source was the working tree at `C:\Users\SESA652755\Documents\Projects\AIS\MDMS`. Decisions 1–32 come from the email.
- The functional reference was the prototype `index.html`. The look follows decision 19: Advansys Light, Manrope, product name "Advansys MDMS".
- The work ran in five phases:
  - A: baseline;
  - B: backend and simulator accuracy;
  - C: frontend on the real API, screen group by screen group;
  - D: deployment, CI and technical documents;
  - E: this document, the Word set and the release archive.
- Each phase has an evidence file under `docs/project/evidence/`.
- Where an answer was unknown, a labelled, reversible default was implemented and logged as an open decision (Q-xx) in `docs/project/open-decisions.md`. None of these defaults is presented as approved.
- Reference material from earlier deliveries in `reference/` was not used as evidence.

## 3. What is delivered

| Part | Content |
|---|---|
| Database | One database with schemas `hes` (landing) and `mdm`: 55 tables generated from one C# model, for PostgreSQL, SQL Server and Oracle (two variants). The `dbtool` program generates, checks, installs and verifies the schema. There are four least-privilege identities. |
| Data layer | `Advansys.Data` (plain ADO.NET) with PostgreSQL, SQL Server, ODBC and Oracle modules. |
| Backend | Clean Architecture API with an in-house mediator (CQRS), JWT, OIDC and demo sign-in modes, and an audit hash chain. |
| Worker | Loops for ingestion and VEE, HES events, usage, billing delivery, housekeeping and partition archive. |
| HES simulator | A .NET service, REST API, command line and Vue control page. It provides ten defect types, device events, back-fill, commissioning, remote commands and manual message injection. |
| Mock billing | Test receiver for billing determinants. The contract is PROPOSED (Q-06). |
| Frontend | Vue 3, TypeScript, Vite, Pinia, PrimeVue with the Advansys theme, ECharts, and six languages (Arabic and Urdu right to left). |
| Deployment | Docker Compose with `demo` and `oidc` profiles (Keycloak); a Windows Server and IIS guide with service scripts; a startup guide. |
| CI | GitHub Actions `ci.yml` (build, tests, drift check, frontend, Playwright mock, supply-chain checks, Compose validation) and `release.yml`. |
| Documents | Markdown sources, ADR-0001 to ADR-0008, C4 levels 1–4, sequence and deployment diagrams, a configuration reference and a technology inventory. Seven Word documents on the Advansys template (section 10). |
| Release archive | `Advansys-MDMS-0.1.0-4bb4c4b90e65.zip`: 483 files, `RELEASE-MANIFEST.json`, `SHA256SUMS`, `STARTUP-GUIDE.md`. Archive SHA-256 `b029c9b0ec4c981d783b0a6a6deea951cba86ee8b16d653cf4fbceed26c68bfb`, re-checked on 2026-12-21. |

## 4. Local run evidence

### 4.1 Automated checks (2026-12-21)

| Check | Result |
|---|---|
| `dotnet build Advansys.Mdms.slnx` (warnings are errors) | **PASS**, 0 warnings |
| Data layer tests | **PASS**, 40/40 |
| Domain tests (VEE, usage calculator, calendar with Cairo daylight saving, audit hash, mediator) | **PASS**, 83/83 |
| HES simulator tests | **PASS**, 50/50 |
| Integration scenarios on PostgreSQL | **PASS**, 25/25 |
| Integration scenarios on SQL Server | **PASS**, 25/25 |
| Database generation and installation tests (PostgreSQL and SQL Server) | **PASS**, 37/37 |
| ODBC to PostgreSQL through psqlODBC | **PASS**, 6/6 |
| Oracle runtime | **BLOCKED**: open-source-only policy, Q-09 |
| `dbtool check` (generated SQL matches the model) | **PASS** |
| Banned-dependency check (MediatR, AutoMapper, EF Core, Dapper, FluentAssertions v8) | **PASS**, 50 dependency files |
| Licence check and SBOM | **PASS**: NuGet 111 and npm 325 packages; CycloneDX files for .NET, the frontend and the control UI |
| Frontend type check, lint and production build | **PASS** |
| Frontend unit tests (Vitest) | **PASS**, 199/199 |
| Locale key parity across the six languages | **PASS** |

Re-run on 2026-12-21 for this document: build, `dbtool check`, frontend type check and Vitest 199/199 all
**PASS**, and the archive checksum matched.

### 4.2 Full stack in Docker Compose

| Service | Result |
|---|---|
| Database, schema installation and verification | healthy; `dbtool verify` 40 checks PASS |
| API, worker, frontend | healthy |
| HES simulator, mock billing, demo seed (profile `demo`) | healthy; the seed completed |
| Keycloak (profile `oidc`) | healthy |

The demo seed imported 1,400 accounts, 2,000 service points, 2,000 devices and 2,000 installations. After two days of
back-fill the database held:
- 560,448 interval values;
- 10,706 measurement days;
- 197 VEE exceptions;
- 1,943 usage transactions delivered to mock billing and acknowledged;
- 57 usage transactions held for review.

### 4.3 Browser tests (Playwright, installed Chrome)

| Run | Result |
|---|---|
| Mock mode, including right to left | **PASS**, 3/3 |
| Real API: all 23 routes, charts in dialogs, Arabic and Urdu on every route | **PASS**, 6/6 |
| OIDC sign-in with authorization code and PKCE against Keycloak | **PASS**, 1/1 |
| Bundled Playwright Chromium download | **FAIL**: the download through the local proxy did not complete, so the installed Chrome was used |

### 4.4 Not run on this machine

- IIS hosting and Windows service registration. The published processes did answer their health checks.
- A GitHub Actions run on GitHub. Nothing was pushed.
- A load test with 1,000,000 meters. Two benchmark runs with 2,000 meters passed, and the sizing model estimates the 1,000,000-meter case.
- Microsoft Entra ID and AD FS sign-in.
- Oracle runtime.

## 5. The 32 decisions

Rule: **MET** only when every part of the decision is implemented and a check on this machine proves it.

| # | Decision | Verdict | Evidence | Remaining |
|---|---|---|---|---|
| 1 | Delivery as a ZIP | PARTIAL | Packaging and clean-extract verification scripts; archive 0.1.0 verified | Commit, then rebuild the archive from that commit |
| 2 | One repository with the listed folders | MET | `backend`, `frontend`, `hes-simulator`, `database`, `docs`, `deploy` | — |
| 3 | Milestones 1–5 | PARTIAL | M1 met; M2 and M3 code complete; M4 on the real API; M5 stack, guides, CI and documents | GitHub run, IIS runtime, release candidate commit |
| 4 | Free and open-source; banned libraries absent | PARTIAL | Banned-dependency and licence checks PASS; SBOM | SqlClient SNI licence note; Oracle (Q-09) |
| 5 | .NET 10 LTS | MET | All projects `net10.0`; SDK 10.0.300 | — |
| 6 | Clean Architecture, CQRS, in-house mediator | PARTIAL | Mediator tests PASS; provider types only in Infrastructure | Handler SQL sits in Application; the API and simulator use the data layer directly. This needs an ADR or a refactor |
| 7 | Plain ADO.NET through `Advansys.Data`; generated SQL | PARTIAL | PostgreSQL, SQL Server (25/25) and ODBC (6/6) | Oracle runtime blocked (Q-09) |
| 8 | Separate worker for VEE, usage, billing | MET | Worker loops healthy in Compose; deliveries acknowledged | — |
| 9 | One database, schemas `hes` and `mdm` | MET | 8 + 47 tables; verified installs | — |
| 10 | Change detection by polling a status column | MET | Claims with `SKIP LOCKED`; 4,060 batches processed in the stack run | — |
| 11 | One row per interval | MET | `mdm.interval_value`; integration scenario including daylight-saving days | — |
| 12 | Designed for 1,000,000+ meters | PARTIAL | Sizing model; benchmark with 2,000 meters | 1,000,000-meter load test |
| 13 | Partitioning, daily totals, bulk loading, archive | PARTIAL | PostgreSQL and SQL Server partitions; archive job verifies before any drop | Oracle runtime; retention periods (Q-05) |
| 14 | Seed of 2,000 meters, configurable | MET | Demo seed: 2,000 devices | — |
| 15 | UTC storage; display zone default Africa/Cairo | MET | Domain tests with Cairo daylight saving | — |
| 16 | PostgreSQL, SQL Server and Oracle selectable | PARTIAL | PostgreSQL and SQL Server integration 25/25 each | Oracle |
| 17 | HES simulator in .NET with a Vue control page | PARTIAL | Service healthy; control page builds and its unit test passes | Control page not checked in a browser |
| 18 | Defects, events, late data, commissioning, commands | PARTIAL | Ten defect types, events, back-fill and commands tested | No run evidence for the commissioning feed |
| 19 | Vue 3, TypeScript, Vite, Pinia, PrimeVue, Advansys theme | MET | Browser screenshot `overview-dashboard-en.png`: "Advansys MDMS", Advansys Light; contrast tests PASS | — |
| 20 | Apache ECharts | MET | Charts on the dashboard and reports and in five dialogs, found by the browser test | — |
| 21 | Six languages; right to left for Arabic and Urdu | PARTIAL | Every route checked in Arabic and Urdu | Native-language review |
| 22 | Sign-in: JWT, OIDC, none (demo) | PARTIAL | JWT scenarios; OIDC with Keycloak in the browser | Entra ID and AD FS; demo mode not re-run |
| 23 | Six roles, permission matrix, editable by admins | PARTIAL | Roles screen edits roles and permissions through the API | Matrix approval (Q-04) |
| 24 | Core MDMS, usage and billing, reports, events and commands | MET | All screens on the real API; integration scenarios | — |
| 25 | Billing outbox and mock REST service | MET | Delivered once despite outage and retries; 1,943 acknowledged | Contract is PROPOSED (Q-06) |
| 26 | Master data: manual, CSV/Excel, REST, HES commissioning | PARTIAL | Manual, CSV/XLSX and REST tested | Commissioning path not run |
| 27 | Docker Compose and Windows Server/IIS guide | PARTIAL | Full Compose stack healthy; guide written | IIS runtime not run |
| 28 | GitHub Actions | PARTIAL | `ci.yml` and `release.yml`; steps pass locally | Run on GitHub |
| 29 | xUnit, Vitest, Playwright; logging and health | PARTIAL | All suites PASS; health endpoints on every host | OpenTelemetry not added |
| 30 | Word on the Advansys template, Markdown sources, C4 at all levels | PARTIAL | C4 1–4, ADRs and guides; seven Word documents on the template | Check the Word layout in Microsoft Word |
| 31 | Configuration reference | MET | `docs/technical/configuration-reference.md` | — |
| 32 | Technology and libraries | MET | Inventory refreshed with transitive dependencies | — |

## 6. Prototype parity (`index.html`)

- No screen imports test fixtures. Every screen in the Overview, Master data, Measurement data, Downstream and
  Administration groups reads and writes through the typed API client.
- Backend endpoints that the prototype needed but the API lacked were added in the backend, with audit, and were
  not faked in the UI. Examples: accept and reject a day, estimation by method, the assignee list, scenario trials
  of a rule set, bulk usage actions and the meter-inventory and interface-activity reports.
- Detail per screen is in `docs/frontend/ui-parity-matrix.md`.
- Known differences:
  - Rule enable/disable asks for the reason in a browser prompt, not a styled dialog.
  - The traceability screen shows static requirement rows taken from `requirements-traceability.md`.
  - On the dashboard charts the legend overlaps the axis title (cosmetic).

## 7. How to run it

The startup guide (`docs/deployment/startup-guide.md`, also `STARTUP-GUIDE.md` in the ZIP) has the full steps. In
short:

```
python deploy/scripts/new-local-env.py
docker compose -f deploy/docker-compose.yml --env-file deploy/.env --profile demo up -d
```

Open the web application at http://localhost:8088. The first administrator is created from `MDMS_ADMIN_USER` and
`MDMS_ADMIN_PASSWORD` in `deploy/.env`, which holds random local passwords and is git-ignored. Add `--profile oidc`
for Keycloak sign-in at http://mdms.localhost:8088.

## 8. Findings and risks

| Finding | Effect | Proposal |
|---|---|---|
| No upgrade path for an existing database (Q-21) | A database installed before a model change can refuse new code values. This was found in a live run and fixed only on the local test database | Fresh installs until go-live, then versioned upgrade scripts from `dbtool` with a `schema_version` check |
| Release built from an uncommitted tree | The manifest records `workingTreeDirty: true` | Commit, then rebuild and re-verify the archive |
| Translations not reviewed by native speakers | Wording risk in five languages | Native review before UAT |
| Bundled Playwright browser cannot be downloaded here | CI on GitHub downloads it, but local runs depend on the installed Chrome | Keep `PW_BROWSER_CHANNEL=chrome` for local runs |
| Template fonts | The brief names Aptos for Word documents. The Advansys template uses Helvetica Neue, which Windows does not include, so Word substitutes another font | Confirm the font with the template owner; the generator keeps the template's styles |

## 9. Decisions requested from Mahmoud Abbas

| Ref | Decision |
|---|---|
| Q-01 | Provide SRS v0.3, so acceptance criteria can be confirmed |
| Q-04 | Approve the role and permission matrix (seeded as PROPOSED) |
| Q-05 | Retention periods per table (archive and drop stay off until set) |
| Q-06, Q-07 | Billing contract; VEE rule order and thresholds (seeded as PROPOSED from `index.html`) |
| Q-09 | Oracle edition and driver under the open-source-only policy |
| Q-21 | Database upgrade approach |
| — | Approval to commit the release candidate and push it, so GitHub Actions can run |

## 10. Document set

| File (`docs/word/`) | Content |
|---|---|
| `ADV-MDMS-Local-Run-and-Publish-Pack.docx` | This document |
| `ADV-MDMS-M1-Architecture-and-Database-Design.docx` | C4 levels 1–4, sequence and deployment diagrams, ADRs, ERD, data dictionary |
| `ADV-MDMS-Technical-Documentation.docx` | Configuration reference, technology inventory, VEE and ingestion rules, sizing model |
| `ADV-MDMS-Installation-and-Operations-Guide.docx` | Deployment guides, startup guide, Windows Server and IIS |
| `ADV-MDMS-HES-Simulator-Guide.docx` | Simulator guide and evidence |
| `ADV-MDMS-User-Guide.docx` | User guide |
| `ADV-MDMS-Test-Plan-and-Report.docx` | Test plan and all evidence records |

The Word files are generated from the Markdown sources by `tools/docs/build_word.py` on the template
`AIS Template (1).docx`. The Markdown files remain the editable source.

## 11. Sign-off

| Role | Name | Date | Result |
|---|---|---|---|
| Prepared by | Mahmoud Abaza | 2026-12-21 | Local run PASS; 14 of 32 decisions met, 18 partly met |
| Reviewed by | | | |
| Approved by | Mahmoud Abbas | | |
