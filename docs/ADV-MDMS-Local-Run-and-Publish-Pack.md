# Advansys MDMS — Local run and publish pack

| Field | Value |
|---|---|
| Document ID | ADV-MDMS-PUB-001 |
| Purpose | Fulfil the request to **run the AI-generated MDMS solution locally** and produce a **publish document for later use** |
| Audience | `<<MANAGER NAME>>` (requester, line manager) · prepared by Mahmoud, Solution Architect |
| Workspace | `C:\Users\SESA652755\Documents\Projects\AIS\MDMS` |
| Run date | 2026-12-13 |
| Environment | Windows 11 Enterprise 10.0.26200, .NET SDK 10.0.300, Docker Desktop 29.10.1 (WSL2), Node/npm (frontend) |
| Model / schema | `0.2.0-m1b` (PostgreSQL) |
| Classification | Internal — DRAFT for later Word packaging (Advansys template compliance open — Q-02) |

**Source of task.** Email from `<<MANAGER NAME>>` (manager) **to** Mahmoud (Solution Architect): run the solution shared from Claude (`https://claude.ai/share/34b73548-58c7-41ff-8a63-776064c14b44`) locally and make a publish document; the solution is defined by the 32 architecture decisions listed in that email.

> **Status 2026-12-16:** this pack still records the 2026-12-13 run. A fresh baseline is in
> [project/evidence/baseline-2026-12-16.md](project/evidence/baseline-2026-12-16.md), the decision scoring is in
> [project/gap-matrix.md](project/gap-matrix.md), and the UI parity is in
> [frontend/ui-parity-matrix.md](frontend/ui-parity-matrix.md). The full rewrite as the publish document is Phase E.
> §6 is corrected: the `.docx` files are **not** in `docs/` or git.

**Rules applied.** Only checks executed in this workspace count as evidence. Claude chat claims of a finished `1.0.0` ZIP are **not** treated as evidence. No secrets, database dumps, or `deploy/.env` contents are included here.

---

## 1. Executive summary

| Question | Answer |
|---|---|
| Was the solution run locally? | **Yes** — build, automated tests, Compose PostgreSQL, schema verify, and live probes of HES simulator, API, Worker, Mock Billing, and the Vue mock UI. |
| Is it ready to publish as a complete 1.0.0 product ZIP? | **No.** Packaging (MDMS-01), full Compose stack (MDMS-27), CI (MDMS-28), configuration reference (MDMS-31), Advansys Word-template compliance (Q-02), and several functional/acceptance items remain open. |
| What can be published later from this pack? | This document + linked Markdown/Word sources + the evidence tables below as the **baseline local-run record** for a future release package. |
| Claude chat vs this repo | The share chat claimed milestones 1–5 complete. This workspace is a **partial but substantial** implementation: database, data layer, HES simulator, API/worker/mock billing hosts, and a mock frontend are present and largely runnable; release packaging and several email decisions are not fully met. |

**Score vs the 32 email decisions (honest, evidence-based):** 0 fully MET · majority PARTIAL · remainder NOT MET. See §5.

---

## 2. Local run — what was started

| Component | Endpoint / location | Observed 2026-12-13 |
|---|---|---|
| PostgreSQL 16 | Docker `mdms-db`, `localhost:55432` | Up (healthy); databases include `mdms`, `mdms_r2`, `mdms_r3`, `mdms_sim`, `mdms_demo` |
| Schema under test | Database `mdms_sim` | `dbtool verify` **40/40 PASS**; model `0.2.0-m1b`; 8 `hes` + 47 `mdm` tables |
| HES simulator | `http://localhost:5080` | `/health/live` 200; `/health/ready` 200; `/api/v1/sim/status` 200 — fleet **2000** meters configured; counters showed prior activity; `POST /start` then `POST /stop` succeeded (sent count advanced during the short run) |
| HES Vue control page | Served from simulator `/` | **Not built in wwwroot for this host** — response: build `hes-simulator/control-ui` (`npm ci && npm run build`). Control-ui sources exist. |
| MDMS API | `http://localhost:5237` | `/health/live` 200; `/health/ready` 200 `Ready` / schema `0.2.0-m1b`; `/openapi/v1.json` 200 (~206 KB); `/docs` 200 (Scalar) |
| MDMS Worker | `http://localhost:5090` | `/health/live` 200; `/health/ready` 200 with loops beating: `ingestion-1/2`, `hes-events`, `usage`, `billing`, `housekeeping` |
| Mock billing | `http://localhost:5183` | Started this session; `/health/live` 200 Healthy |
| Frontend (M4a mock) | `http://localhost:5175` | Vite mock mode; sign-in as `adm` / `Password1!` reached **Operations overview** dashboard (title still “Nour Utilities MDMS” — branding gap) |

**Note on HES landing data in `mdms_sim`:** at probe time `hes.meter` ≈ **2011** rows, `hes.read_batch` ≈ **5070** rows, all with status `NEW`. Worker readiness loops were beating; end-to-end claim/VEE progress on this specific database was **not** fully proven in this session (separate prior evidence may exist under `docs/project/evidence/`).

---

## 3. Automated verification (this session)

| # | Check | Command | Exit | Result | Evidence |
|---|---|---|---|---|---|
| 1 | Solution build (warnings as errors) | `dotnet build Advansys.Mdms.slnx` | 0 | **PASS** | 0 warnings, 0 errors |
| 2 | Data-layer tests | `dotnet test --project shared/tests/Advansys.Data.Tests` | 0 | **PASS** | 40 / 40 |
| 3 | Domain tests (incl. Cairo DST) | `dotnet test --project backend/tests/Advansys.Mdms.Domain.Tests` | 0 | **PASS** | 12 / 12 |
| 4 | Database generation + integration | `dotnet test --project database/tests/Advansys.Mdms.Database.Tests` | 0 | **PASS** | 37 / 37 (uses Testcontainers PostgreSQL) |
| 5 | HES simulator tests | `dotnet test --project hes-simulator/tests/Advansys.HesSim.Tests` | 0 | **PASS** | 40 / 40 |
| 6 | Frontend typecheck | `npm run typecheck` (frontend/) | 0 | **PASS** | `vue-tsc` |
| 7 | Frontend unit tests | `npm run test` | 0 | **PASS** | 15 / 15 Vitest |
| 8 | Locale key parity | `npm run locale:parity` | 0 | **PASS** | 2 / 2 |
| 9 | Generated SQL drift gate | `dbtool check` | 0 | **PASS** | “OK: generated files match the model.” |
| 10 | Install verify on Compose DB | `dbtool verify` on `mdms_sim` | 0 | **PASS** | 40 checks (schemas, seed, privileges, partitions) |
| 11 | Live service probes | HTTP GET/POST as in §2 | — | **PASS** | HES, API, Worker, MockBilling, frontend |
| 12 | Playwright browser suite | — | — | **NOT RUN** this session | Frontend e2e present; Chromium install previously flaky on this machine |
| 13 | GitHub Actions | — | — | **NOT RUN** | No `.github/workflows` in repo |
| 14 | Release ZIP packaging | — | — | **NOT RUN** | No versioned delivery ZIP / publish manifest |

Supporting provider evidence (prior same-day work, not re-run in full here): [evidence/data-providers.md](project/evidence/data-providers.md), [evidence/m2-simulator.md](project/evidence/m2-simulator.md).

---

## 4. How to reproduce the local run

Prerequisites: .NET SDK 10.0.300, Docker Compose v2, Node/npm for frontend and (optional) HES control UI.

```bash
# From repo root
dotnet build Advansys.Mdms.slnx
python deploy/scripts/new-local-env.py          # once; writes git-ignored deploy/.env
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d db

# Empty database only — installer refuses re-install
# PowerShell:
pwsh database/scripts/init-local-postgres.ps1 -Database mdms_sim
# or use an already-installed DB such as mdms_sim and only: dbtool verify

dotnet test --project shared/tests/Advansys.Data.Tests
dotnet test --project backend/tests/Advansys.Mdms.Domain.Tests
dotnet test --project database/tests/Advansys.Mdms.Database.Tests
dotnet test --project hes-simulator/tests/Advansys.HesSim.Tests
```

Hosts (Development; connection strings and secrets from `deploy/.env` via environment variables — **do not commit**):

| Host | Typical URL | Notes |
|---|---|---|
| HES simulator | http://localhost:5080 | `Simulator__Database__ConnectionString` → login `mdms_hes` |
| API | http://localhost:5237 | `Mdms__Database__*` → `mdms_app`; Auth Jwt or None-demo |
| Worker | http://localhost:5090 | Same DB as API; loops for ingestion/usage/billing |
| Mock billing | http://localhost:5183 | Test receiver only (Q-06 contract is PROPOSED) |
| Frontend | http://localhost:5175 (or next free Vite port) | `npm run dev` mock mode; demo users `ops`/`dqa`/`bil`/`int`/`aud`/`adm`, password `Password1!` |
| HES control UI | build into simulator `wwwroot` | `cd hes-simulator/control-ui && npm ci && npm run build` |

Compose today starts **PostgreSQL only**. API, worker, simulator, mock billing, and frontend are run as local processes (full stack Compose is still a gap — MDMS-27).

---

## 5. Email architecture decisions (1–32) — publish readiness

Verdict rule: **MET** only when every part has evidence from this build. **PARTIAL** = structure or incomplete evidence. **NOT MET** = missing deliverable or behaviour.

| # | Topic | Email decision | Verdict | Local-run / codebase note | Publish blocker? |
|---|---|---|---|---|---|
| 1 | Delivery | Zip file | **NOT MET** | No versioned ZIP, checksums, or clean-extract startup pack | **Yes** |
| 2 | Repository | One repo with listed folders | **PARTIAL** | Folders present (`backend/`, `frontend/`, `hes-simulator/`, `database/`, `docs/`, `deploy/`, plus `shared/`); README partly stale | No (doc fix) |
| 3 | Phasing | Milestones 1–5 | **PARTIAL** | Substantial M1–M4 code; M5 packaging missing; status docs lag the tree | Soft |
| 4 | Licences | Free/OSS; no MediatR/AutoMapper/FluentAssertions v8 | **PARTIAL** | Banned libs absent; Aptos/Oracle edition notes open; no CI licence gate | Soft |
| 5 | Runtime | .NET 10 LTS | **PARTIAL** | SDK/build PASS; hosts running; publish mode not recorded | Soft |
| 6 | Architecture | Clean Architecture + CQRS + in-house mediator | **PARTIAL** | Layers + mediator + live API/worker present | Soft |
| 7 | Data access | Plain ADO.NET Advansys.Data; generated SQL | **PARTIAL** | PostgreSQL proven; SQL Server path evidenced earlier; Oracle runtime blocked by OSS policy | Soft |
| 8 | Processing | Separate worker (VEE, usage, billing) | **PARTIAL** | Worker process live with loops; full pipeline acceptance still open | Soft |
| 9 | DB model | One DB, `hes` + `mdm` | **PARTIAL** | Verified on `mdms_sim` (8+47 tables, roles) | Soft |
| 10 | Change detection | Poll status column | **PARTIAL** | Claim primitives + worker ingestion loops; duplicate/recovery suite not re-proven here | Soft |
| 11 | Interval storage | One row per interval | **PARTIAL** | Schema present; production-scale write path not load-proven | Soft |
| 12 | Scale | 1,000,000+ meters design | **NOT MET** | No sizing model / load-test report in publish pack | Soft (doc) |
| 13 | Scale design | Partitioning, daily totals, bulk, archive | **PARTIAL** | Partitions + bulk on PG; archive job / retention still disabled by design (Q-05) | Soft |
| 14 | Seed data | 2,000 meters configurable | **PARTIAL** | HES fleet defaults 1400+600; Production refuse guards exist; demo-off-in-prod packaging incomplete | Soft |
| 15 | Time | UTC; TZ configurable (default Africa/Cairo) | **PARTIAL** | Domain tests PASS; HES status reports Africa/Cairo | Soft |
| 16 | DB providers | PG / SQL Server / Oracle configurable | **PARTIAL** | PG full; SQL Server smoke/module evidenced; Oracle scripts only | Soft |
| 17 | HES simulator | .NET + Vue control page | **PARTIAL** | .NET service **running**; Vue control-ui sources exist but **not built** into the running host | Soft |
| 18 | HES data | 10 defects, events, late/backfill, commissioning, commands | **PARTIAL** | Tests 40/40 PASS; live feed start/stop PASS; full scenario matrix not re-run this session | Soft |
| 19 | UI library | Vue 3 + TS + Vite + Pinia + PrimeVue Advansys theme | **PARTIAL** | Stack present; brand still “Nour Utilities”; Manrope/Advansys Light incomplete | Soft |
| 20 | Charts | Apache ECharts | **PARTIAL** | Dashboard charts present in mock UI | Soft |
| 21 | Languages | EN/AR/FR/ZH/ES/UR; RTL AR/UR | **PARTIAL** | Six locales + parity PASS; native review pending | Soft |
| 22 | Sign-in | JWT / OIDC / none (demo) | **PARTIAL** | Modes implemented; running API reported Jwt config endpoint; None-demo guards exist; Keycloak not in Compose | Soft |
| 23 | Roles | Six SRS roles + matrix; admin-editable | **PARTIAL** | Six roles + PROPOSED grants seeded; matrix not owner-approved (Q-04) | Soft |
| 24 | Features | Core MDMS + usage/billing + reports + events/commands | **PARTIAL** | Large surface in API/UI; many screens still mock/fixture; functional UAT incomplete | Soft |
| 25 | Billing | Outbox + mock REST | **PARTIAL** | MockBilling health PASS; outbox schema/worker loop present; contract Q-06 open | Soft |
| 26 | Master data | Manual, CSV/Excel, REST, HES commissioning | **PARTIAL** | Paths partially coded; Q-15 path-count; E2E not closed | Soft |
| 27 | Deployment | Docker Compose + Windows Server/IIS guide | **NOT MET** | Compose = DB only; IIS guide not delivered as verified pack | **Yes** |
| 28 | CI | GitHub Actions | **NOT MET** | No workflows | **Yes** |
| 29 | Quality | xUnit, Vitest, Playwright; logging + health | **PARTIAL** | xUnit/Vitest PASS; health live/ready PASS; Playwright NOT RUN; OTel incomplete | Soft |
| 30 | Docs | Word (Advansys template) + MD; C4 all levels; etc. | **PARTIAL** | Word files exist under `docs/`; template compliance Q-02; C4 L3–4 incomplete | Soft |
| 31 | Docs: configuration | Configuration Reference | **NOT MET** | Code comments cite a missing `docs/technical/configuration-reference.md` | **Yes** |
| 32 | Docs: technology | Technology and libraries section | **PARTIAL** | `docs/technical/technology-inventory.md` exists; needs refresh vs current pins | Soft |

---

## 6. Existing document set (for later Word publish)

**Correction (2026-12-16):** these Word files are **not** in `docs/` and not in git. Copies exist only in the git-ignored, confidential `reference/generated-docs/` folder on one workstation. They come from the prior AI delivery, are not evidence for this build, and will be **regenerated** from the Markdown sources in Phase E (`docs/word/`).

| File | Role |
|---|---|
| `ADV-MDMS-M1-Architecture-and-Database-Design.docx` | Architecture + database design |
| `ADV-MDMS-System-Requirements.docx` | Hardware/software sizing |
| `ADV-MDMS-Technical-Documentation.docx` | Technical documentation |
| `ADV-MDMS-HES-Simulator-Guide.docx` | Simulator guide |
| `ADV-MDMS-User-Guide.docx` | User guide |
| `ADV-MDMS-Installation-and-Operations-Guide.docx` | Install / ops |
| `ADV-MDMS-Test-Plan-and-Report.docx` | Test plan |
| `ADV-MDMS-Release-Notes.docx` | Release notes |
| `ADV-MDMS-Handover-Pack.docx` | Handover |
| `ADV-MDMS-Delivery-Status.docx` | Delivery status (may overstate completeness vs this pack) |

Markdown control docs to keep authoritative until Word is regenerated from template:

- [project/status.md](project/status.md)
- [project/requirements-traceability.md](project/requirements-traceability.md)
- [project/open-decisions.md](project/open-decisions.md)
- [project/audit-2026-12-13.md](project/audit-2026-12-13.md) *(baseline audit; some verdicts predate later same-day code)*
- [technical/technology-inventory.md](technical/technology-inventory.md)
- [architecture/c4-initial.md](architecture/c4-initial.md)
- [adr/](adr/)

**Open before formal Word publish:** confirm Advansys Word template (Q-02), regenerate Word from Markdown with Aptos branding, add this PUB-001 as the local-run evidence annex.

---

## 7. Publish checklist (use later)

When packaging a release ZIP for the manager's “publish” request:

1. [ ] Tag / version (SemVer) and changelog entry  
2. [ ] Clean tree: no `deploy/.env`, no DB volumes, no `bin`/`obj`/`node_modules`/`TestResults`  
3. [ ] Manifest + SHA256 checksums for all packaged files  
4. [ ] Startup guide covering DB init + five hosts + frontend  
5. [ ] Re-run §3 checks on a clean machine; attach exit codes  
6. [ ] Build HES `control-ui` into `wwwroot` before `dotnet publish`  
7. [ ] Full Compose profile (or documented process-based alternative)  
8. [ ] GitHub Actions green at the tagged revision  
9. [ ] Configuration Reference document complete  
10. [ ] Technology inventory refreshed (NuGet + npm + images + licences)  
11. [ ] Word set regenerated from confirmed Advansys template  
12. [ ] Decision table §5 re-scored; claim MET only with evidence  

---

## 8. Recommended next actions (for SA / delivery)

1. **Build HES control UI** into the running simulator (`hes-simulator/control-ui`).  
2. **Prove worker claim path** on `mdms_sim` (batches leave `NEW`) and record counts.  
3. **Author `docs/technical/configuration-reference.md`** (MDMS-31).  
4. **Refresh README + status.md** so they match the live hosts (they currently understate progress).  
5. **Add Compose services** for API/worker/HES/mock/frontend (or an explicit “process map” until then).  
6. **Add GitHub Actions** workflow for build + PostgreSQL tests + frontend checks.  
7. **Resolve Q-02** (Word template) and regenerate Word deliverables including this pack as annex.  
8. Only then produce the versioned **publish ZIP** (MDMS-01).

---

## 9. Sign-off block (for later)

| Role | Name | Date | Result |
|---|---|---|---|
| Prepared by (Mahmoud, Solution Architect) | | | |
| Local run executed by | | 2026-12-13 | PASS (partial product; see §1–§5) |
| Solution Architect review | | | |
| Requester / approver (`<<MANAGER NAME>>`) | | | |

---

*End of ADV-MDMS-PUB-001.*
