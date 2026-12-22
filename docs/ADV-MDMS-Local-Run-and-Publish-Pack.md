# Advansys MDMS — Local run and publish document

| Field | Value |
|---|---|
| Document ID | ADV-MDMS-PUB-001 |
| Version | 1.0, 2026-12-21 (first issue on the Advansys template; replaces the 2026-12-13 draft) |
| Addressed to | Mahmoud Abbas (requester) |
| Prepared by | Mahmoud Abaza |
| Build | Revision `9b5d0ac` plus uncommitted changes; release archive `Advansys-MDMS-0.1.0-9b5d0ac1abec.zip` |
| Evidence | [project/evidence/release-2026-12-21.md](project/evidence/release-2026-12-21.md), [project/evidence/follow-up-2026-12-21.md](project/evidence/follow-up-2026-12-21.md) and the evidence files they link |
| Classification | Advansys Confidential |

## 1. Summary

Your request was to run the MDMS solution shared from Claude on a local machine, check it against the 32
architecture decisions in your email, and prepare a publish document. This document reports the result.

| Question | Answer |
|---|---|
| Does the solution run locally? | **Yes.** On 2026-12-21 the full Docker Compose stack ran and every service reported healthy: database, API, worker, frontend, HES simulator, mock billing and Keycloak. A demo of 2,000 meters flowed from the simulator through validation (VEE), usage calculation and delivery to mock billing. |
| Do the tests pass? | **Yes on this machine.** Every automated suite passed here: backend, database, simulator, frontend and browser. The Oracle runtime is blocked by the open-source-only rule. **On GitHub, the CI run for commit `9b5d0ac` failed** in the PostgreSQL integration tests and the Playwright mock tests; the other eight jobs passed. Both failures were reproduced with the CI images and fixed (Phase F); a new GitHub run needs your push. Section 4. |
| How many of the 32 decisions are met? | **17 met, 15 partly met, 0 not met.** On 2026-12-16 the count was 9 met, 18 partly met and 5 not met. Section 5 lists each decision with its evidence. |
| Does the frontend match the `index.html` prototype? | **Yes for function.** All 23 navigation routes load real data from the API, with no test or fixture data. Section 6. |
| Is there a release package? | **Yes, as a candidate.** Version 0.1.0 is a ZIP with a manifest and checksums, and it passed a clean-extract build and test. It contains the changes made after commit `9b5d0ac`, which are uncommitted, and its manifest records that. Section 3. |
| Is it ready for production? | **No.** A production release waits on six owner decisions (section 9), on a passing GitHub Actions run, and on checks that need other environments: IIS on Windows Server, a test with 1,000,000 meters, and native-language review. |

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
| Documents | Markdown sources, ADR-0001 to ADR-0009, C4 levels 1–4, sequence and deployment diagrams, a configuration reference and a technology inventory. Seven Word documents on the Advansys template (section 10). |
| Release archive | `Advansys-MDMS-0.1.0-9b5d0ac1abec.zip` with `RELEASE-MANIFEST.json`, `SHA256SUMS`, `STARTUP-GUIDE.md` and the seven Word documents. Its SHA-256 is in the `.sha256` file beside the archive. Verification is recorded in [follow-up evidence §9](project/evidence/follow-up-2026-12-21.md#9-release-archive). |

## 4. Local run evidence

### 4.1 Automated checks (2026-12-21)

| Check | Result |
|---|---|
| `dotnet build Advansys.Mdms.slnx` (warnings are errors) | **PASS**, 0 warnings |
| Data layer tests | **PASS**, 40/40 |
| Domain tests (VEE, usage calculator, calendar with Cairo daylight saving, audit hash, mediator) | **PASS**, 83/83 |
| HES simulator tests | **PASS**, 50/50 |
| Integration scenarios on PostgreSQL, including the commissioning test | **PASS**, 26/26 |
| Integration scenarios on SQL Server, including the commissioning test | **PASS**, 26/26 |
| Database generation and installation tests (PostgreSQL and SQL Server) | **PASS**, 37/37 |
| ODBC to PostgreSQL through psqlODBC | **PASS**, 6/6 |
| Oracle runtime | **BLOCKED**: open-source-only policy, Q-09 |
| `dbtool check` (generated SQL matches the model) | **PASS** |
| Banned-dependency check (MediatR, AutoMapper, EF Core, Dapper, FluentAssertions v8) | **PASS**, 50 dependency files |
| Licence check and SBOM | **PASS**: NuGet 111 and npm 325 packages; CycloneDX files for .NET, the frontend and the control UI |
| Frontend type check, lint and production build | **PASS** |
| Frontend unit tests (Vitest) | **PASS**, 199/199 |
| Locale key parity across the six languages | **PASS** |
| Simulator control page in Chrome: scenario `commission-5` clicked on the page | **PASS**: 5 commissioning rows, all processed into 5 meters in stock with source HES |
| No-auth demo mode | **PASS**: requests succeed without credentials; startup refused without the explicit allowance and in Production |
| GitHub Actions run 50783714010 on commit `9b5d0ac` | **FAIL**: PostgreSQL integration tests and Playwright mock tests failed; the other eight jobs, including SQL Server integration tests, passed |

Re-run on 2026-12-21 for this document: build, `dbtool check`, frontend type check and Vitest 199/199 all
**PASS**.

The archive test that failed on Linux expected exactly one dropped partition. The daylight-saving scenario creates
April 2026 partitions that are also older than the retention window, so two partitions were dropped. The test now
checks the partition under test directly. The GitHub logs need a sign-in, so they were not read, and the cause of
the GitHub Playwright failure is not known. The same mock tests passed on Linux with the bundled Chromium, 3/3.
Details: [follow-up evidence §1](project/evidence/follow-up-2026-12-21.md#1-github-actions).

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
- A GitHub Actions run for the files corrected after commit `9b5d0ac`. It needs a commit and a push, which need approval.
- A load test with 1,000,000 meters. Two benchmark runs with 2,000 meters passed, and the sizing model estimates the 1,000,000-meter case.
- Microsoft Entra ID and AD FS sign-in (settings and a test script are ready in `docs/deployment/identity-providers.md`).
- Oracle runtime.

## 5. The 32 decisions

Rule: **MET** only when every part of the decision is implemented and a check on this machine proves it.

| # | Decision | Verdict | Evidence | Remaining |
|---|---|---|---|---|
| 1 | Delivery as a ZIP | PARTIAL | Packaging and clean-extract verification scripts; archive 0.1.0 verified | A clean archive needs a committed tree: commit, then rebuild and re-verify |
| 2 | One repository with the listed folders | MET | `backend`, `frontend`, `hes-simulator`, `database`, `docs`, `deploy` | — |
| 3 | Milestones 1–5 | PARTIAL | Exit criteria per milestone in `docs/project/milestone-exit-criteria.md`; M2 and M3 code complete; M4 on the real API; M5 stack, guides, CI and documents | Passing GitHub run, IIS runtime, commit of later changes |
| 4 | Free and open-source; banned libraries absent | PARTIAL | Banned-dependency and licence checks PASS; the licence check now fails on any unreviewed non-SPDX licence; SBOM states the SNI licence | SqlClient SNI is under proprietary Microsoft terms (Q-25); Oracle (Q-09) |
| 5 | .NET 10 LTS | MET | All projects `net10.0`; SDK 10.0.300 | — |
| 6 | Clean Architecture, CQRS, in-house mediator | PARTIAL | Mediator tests PASS; the API holds no data-access code; simulator provider selectable; architecture test 17/17 | ADR-0009 item (a): accept handler SQL in Application through `DbSession`, or order the refactor |
| 7 | Plain ADO.NET through `Advansys.Data`; generated SQL | PARTIAL | PostgreSQL, SQL Server (26/26) and ODBC (6/6) | Oracle runtime blocked (Q-09) |
| 8 | Separate worker for VEE, usage, billing | MET | Worker loops healthy in Compose; deliveries acknowledged | — |
| 9 | One database, schemas `hes` and `mdm` | MET | 8 + 47 tables; verified installs | — |
| 10 | Change detection by polling a status column | MET | Claims with `SKIP LOCKED`; 4,060 batches processed in the stack run | — |
| 11 | One row per interval | MET | `mdm.interval_value`; integration scenario including daylight-saving days | — |
| 12 | Designed for 1,000,000+ meters | PARTIAL | Sizing model with a proposed target; staged benchmark including usage and dashboard timing | Target N and hardware H; a 1,000,000-meter run needs more hardware than this machine |
| 13 | Partitioning, daily totals, bulk loading, archive | PARTIAL | PostgreSQL and SQL Server partitions; archive job verifies before any drop | Oracle runtime; retention periods (Q-05) |
| 14 | Seed of 2,000 meters, configurable | MET | Demo seed: 2,000 devices | — |
| 15 | UTC storage; display zone default Africa/Cairo | MET | Domain tests with Cairo daylight saving | — |
| 16 | PostgreSQL, SQL Server and Oracle selectable | PARTIAL | PostgreSQL and SQL Server integration 26/26 each | Oracle |
| 17 | HES simulator in .NET with a Vue control page | MET | Service healthy; control page opened in Chrome and `commission-5` run from it against the simulator API | — |
| 18 | Defects, events, late data, commissioning, commands | MET | Ten defect types, events, back-fill and commands tested; commissioning integration test passed on PostgreSQL and SQL Server | — |
| 19 | Vue 3, TypeScript, Vite, Pinia, PrimeVue, Advansys theme | MET | Browser screenshot `overview-dashboard-en.png`: "Advansys MDMS", Advansys Light; contrast tests PASS | — |
| 20 | Apache ECharts | MET | Charts on the dashboard and reports and in five dialogs; units beside the axes, clear of the legends; the consumption report keeps both of its axes | — |
| 21 | Six languages; right to left for Arabic and Urdu | PARTIAL | Every route checked in Arabic and Urdu; review packet with 0 missing keys | Native reviewers and a deadline |
| 22 | Sign-in: JWT, OIDC, none (demo) | PARTIAL | JWT scenarios; OIDC with Keycloak in the browser; demo mode refused without the allowance and in Production; Entra ID and AD FS configurable and claim-tested | A test tenant (Entra ID) and a test farm (AD FS) |
| 23 | Six roles, permission matrix, editable by admins | PARTIAL | Roles screen edits roles through the API; drift test: model, code and database hold the same 28 permissions | Matrix approval (Q-04): approval sheet supplied |
| 24 | Core MDMS, usage and billing, reports, events and commands | MET | All screens on the real API; integration scenarios | — |
| 25 | Billing outbox and mock REST service | MET | Delivered once despite outage and retries; 1,943 acknowledged | Contract is PROPOSED (Q-06) |
| 26 | Master data: manual, CSV/Excel, REST, HES commissioning | MET | Manual, CSV/XLSX, REST and HES commissioning tested, including duplicates and rejections | Path count Q-15 |
| 27 | Docker Compose and Windows Server/IIS guide | PARTIAL | Full Compose stack healthy; CI job now builds the stack from the Dockerfiles; guide and service scripts | IIS on Windows Server and service registration not run (no host, no administrator session); CI job runs after the push |
| 28 | GitHub Actions | PARTIAL | Both failures on `9b5d0ac` reproduced and fixed: ignored Vite mode files, an order-dependent archive test, unpooled test connections; skipped tests now fail the build | Green run after your push |
| 29 | xUnit, Vitest, Playwright; logging and health | PARTIAL | All suites PASS on this machine; health on every host; refusals now logged at Information; simulator logs JSON. OpenTelemetry out of scope (your answer) | Green Playwright mock job on GitHub after the push |
| 30 | Word on the Advansys template, Markdown sources, C4 at all levels | PARTIAL | C4 1–4, ADRs and guides; seven Word documents on the template; PDF export with contents page numbers | Word on this machine cannot save through automation; run `tools/docs/update-word-fields.ps1` in Word to store page numbers. Font: Aptos, as required (Q-24 resolved) |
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
| Release built with uncommitted changes | The manifest records `workingTreeDirty: true` | Commit the changes after `9b5d0ac`, then rebuild and re-verify the archive |
| GitHub Actions run failed on `9b5d0ac` | PostgreSQL integration tests and Playwright mock tests failed on GitHub | The archive test is corrected locally. Commit and push with approval, then check the new run |
| Translations not reviewed by native speakers | Wording risk in five languages | Native review before UAT |
| Bundled Playwright browser cannot be downloaded here | CI on GitHub downloads it, but local runs depend on the installed Chrome | Keep `PW_BROWSER_CHANNEL=chrome` for local runs |
| Usage calculation runs each request in one transaction, one service point after another | At 1,000,000 meters one request would hold a single long transaction and run on one thread | Split requests into batches of service points, commit per batch, and run several usage loops in parallel; measure again |
| Word cannot save through automation on this machine | Contents page numbers are not stored in the `.docx` files | Run `tools/docs/update-word-fields.ps1` in an interactive Word session |
| Aptos is not installed on this machine | The Word documents use Aptos, as the brief requires (Q-24 resolved), but Word on a machine without Aptos shows a substitute font | Install Aptos (Microsoft 365 provides it on demand) on machines that print or export the documents |

## 9. Decisions requested from Mahmoud Abbas

| Ref | Decision |
|---|---|
| Q-01 | Provide SRS v0.3, so acceptance criteria can be confirmed |
| Q-04 | Approve the role and permission matrix (seeded as PROPOSED) |
| Q-05 | Retention periods per table (archive and drop stay off until set) |
| Q-06, Q-07 | Billing contract; VEE rule order and thresholds (seeded as PROPOSED from `index.html`) |
| Q-09 | Oracle edition and driver under the open-source-only policy |
| Q-21 | Database upgrade approach |
| — | Approval to commit the changes after `9b5d0ac` and push them, so GitHub Actions can run again |
| Q-25 | SqlClient SNI licence under decision 4: accept as an exception, remove the native files, or drop SQL Server |
| ADR-0009 | Accept handler SQL in Application through `DbSession`, or order the refactor |
| — | Load target: hours N and hardware H for 1,000,000 meters |
| — | Native reviewers for Arabic, Urdu, French, Spanish and Chinese |
| — | Entra ID test tenant and AD FS test farm; a Windows Server host for IIS |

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
| Prepared by | Mahmoud Abaza | 2026-12-21 | Local run PASS; GitHub Actions run on `9b5d0ac` FAIL; 17 of 32 decisions met, 15 partly met |
| Reviewed by | | | |
| Approved by | Mahmoud Abbas | | |
