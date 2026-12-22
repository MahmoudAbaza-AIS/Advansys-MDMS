# Milestone exit criteria (decision MDMS-03)

Created: 2026-12-21; updated the same day after Phase F ([phase-f-2026-12-21.md](evidence/phase-f-2026-12-21.md)). Revision `9b5d0ac` plus uncommitted changes.

**Where the criteria come from.** The engagement brief, which defines the five milestones, is not in the repository.
These criteria come from the Milestone column of [requirements-traceability.md §1](requirements-traceability.md#1-manager-decisions-32):
each decision becomes a criterion of the milestones it is mapped to. The owner confirmed these criteria on
2026-12-21 (Q-23).

**Rules.**
- A milestone exits only when every one of its criteria is PASS, both locally and in CI where a CI job exists.
- Statuses are PASS / FAIL / BLOCKED / NOT RUN only.
- The CI column refers to GitHub Actions run [50783714010](https://github.com/MahmoudAbaza-AIS/Advansys-MDMS/actions/runs/50783714010) on commit `9b5d0ac`.
  - "n/a" means no CI job covers the criterion.
  - "NOT RUN" means the code that the local check used is not in a pushed commit.
- Verdicts here are the authority for the decision-3 rows in [gap-matrix.md](gap-matrix.md), [status.md](status.md)
  and the publish document §5.

Evidence abbreviations:
- **REL** = [evidence/release-2026-12-21.md](evidence/release-2026-12-21.md)
- **FU** = [evidence/follow-up-2026-12-21.md](evidence/follow-up-2026-12-21.md)
- **DP** = [evidence/data-providers.md](evidence/data-providers.md)
- **LB** = [evidence/load-benchmark-2026-12-20.md](evidence/load-benchmark-2026-12-20.md)

## Summary

| Milestone | Exit status 2026-12-21 (after Phase F) | Criteria not PASS, and what unblocks them |
|---|---|---|
| M1 Architecture and database | **PARTIAL** | M1-07 Oracle (Q-09); M1-08 CI re-run (owner push); M1-10 matrix approval (Q-04) |
| M2 HES simulator | **PARTIAL** | M2-03 CI run of the commissioning test (owner push) |
| M3 Backend, worker, integrations | **PARTIAL** | M3-01 ADR-0009 (a) (owner); M3-03, M3-07, M3-10 CI re-run (owner push); M3-06 Oracle (Q-09); M3-09 Entra ID and AD FS access; M3-11 target and hardware |
| M4 Frontend | **PARTIAL** | M4-05 native reviewers; M4-06 CI re-run (owner push); M4-08 role CRUD from the UI (see Phase Z); M4-09 Q-04 |
| M5 Deployment, docs, release | **PARTIAL** | M5-02 and M5-04 owner push; M5-03 Windows Server host; M5-05 owner commit; M5-07 Q-25 and Q-09; M5-08 interactive Word run |

## M1 — Architecture and database

| ID | Criterion | Decision | Local | CI | Evidence |
|---|---|---|---|---|---|
| M1-01 | One repository with the six folders; README explains them and startup | 02 | PASS | n/a | [README.md](../../README.md); [gap-matrix.md](gap-matrix.md) row 2 |
| M1-02 | .NET 10 solution builds with warnings as errors | 05 | PASS | PASS | FU §2; run 50783714010 job `.NET build` |
| M1-03 | Schema generated from `MdmsModel.cs`; `dbtool check` passes | 07 | PASS | PASS | FU §2; job `dbtool check` |
| M1-04 | One database, schemas `hes` and `mdm`, four least-privilege identities; install and verify | 09 | PASS | NOT RUN | REL §2 (`dbtool verify` 40 checks) |
| M1-05 | Database generation and install tests on PostgreSQL and SQL Server, including privilege and concurrent-claim tests | 07, 10, 13, 16 | PASS, 37/37 | SQL Server PASS; PostgreSQL job FAIL (in its integration step) | FU §1, §2 |
| M1-06 | One row per interval; 23- and 25-hour local days | 11, 15 | PASS | PASS (Domain unit job) | FU §2 (Domain 83/83, Integration 26/26) |
| M1-07 | Oracle scripts (both variants) installed and run | 07, 13, 16 | BLOCKED (Q-09) | n/a | DP §4 |
| M1-08 | Partition archive: archive verified before drop; drop disabled by default | 13 | PASS (test now order-independent) | FAIL on `9b5d0ac`; corrected run BLOCKED on the owner push | REL §5; [PF](evidence/phase-f-2026-12-21.md) WP-03 |
| M1-09 | C4 levels 1–4, sequence diagrams, ADRs | 30 | PASS (files present) | n/a | `docs/architecture/`, [docs/adr/](../adr/README.md) |
| M1-10 | Six roles with an approved permission matrix | 23 | BLOCKED (Q-04; approval sheet delivered; drift test PASS) | n/a | [role-matrix-approval.md](evidence/role-matrix-approval.md) |

## M2 — HES simulator

| ID | Criterion | Decision | Local | CI | Evidence |
|---|---|---|---|---|---|
| M2-01 | .NET simulator service writes landing data to `hes` | 17 | PASS on PostgreSQL and SQL Server (Phase F) | PASS (unit job on `9b5d0ac`) | [PF](evidence/phase-f-2026-12-21.md) WP-04 A-3 |
| M2-02 | Ten defect types, late data and back-fill, device events, remote commands | 18 | PASS | PASS (unit job); command scenario U08 in the failed PostgreSQL job | FU §1–2 |
| M2-03 | Commissioning feed: processed, duplicate and rejected rows | 18, 26 | PASS (PostgreSQL and SQL Server) | BLOCKED on the owner push (test is uncommitted) | FU §3 |
| M2-04 | Vue control page operated in a browser against the simulator API | 17 | PASS | n/a | FU §4 |
| M2-05 | Default fleet of 2,000 meters, configurable; demo seed refused in Production | 14 | PASS | n/a | REL §2 (2,000-meter seed); [phase-f-2026-12-21.md](evidence/phase-f-2026-12-21.md) P0-2 (Production refusal) |

## M3 — Backend, worker, integrations

| ID | Criterion | Decision | Local | CI | Evidence |
|---|---|---|---|---|---|
| M3-01 | Clean layers: no provider types above Infrastructure; in-house mediator | 06 | Architecture test PASS 17/17; mediator tests PASS; API without data-access code. ADR-0009 (a) awaits the owner | BLOCKED on the owner push (new CI step) | [PF](evidence/phase-f-2026-12-21.md) WP-04 |
| M3-02 | Separate worker: ingestion and VEE, events, usage, billing, housekeeping, archive | 08 | PASS | n/a | REL §2 |
| M3-03 | Integration scenarios on PostgreSQL | 10, 11, 24, 25, 26 | PASS (root causes of the CI failure fixed) | FAIL on `9b5d0ac`; corrected run BLOCKED on the owner push | [PF](evidence/phase-f-2026-12-21.md) WP-03 |
| M3-04 | Integration scenarios on SQL Server | 07, 16 | PASS, 26/26 | PASS | FU §1–2 |
| M3-05 | ODBC provider pair | 07, 16 | PASS, 6/6 (PostgreSQL via psqlODBC) | n/a | DP §3 |
| M3-06 | Oracle provider runtime | 07, 16 | BLOCKED (Q-09) | n/a | DP §4 |
| M3-07 | Billing outbox and mock billing; delivered once despite outage and retries | 25 | PASS | FAIL on `9b5d0ac` (inside the PostgreSQL job); corrected run BLOCKED on the owner push | REL §2; FU §2 |
| M3-08 | Sign-in: JWT, Keycloak OIDC, no-auth demo refused in Production | 22 | PASS | n/a | REL §4; FU §6 |
| M3-09 | Sign-in with Microsoft Entra ID and AD FS | 22 | Claim mapping PASS 11/11; runtime BLOCKED (no tenant, no farm) | n/a | [PF](evidence/phase-f-2026-12-21.md) WP-09; [identity-providers.md](../deployment/identity-providers.md) |
| M3-10 | Structured logs, correlation IDs, live/ready on every host | 29 | PASS after fixes (refusals at Information, simulator JSON logs; tests added) | BLOCKED on the owner push | [PF](evidence/phase-f-2026-12-21.md) decision 29 |
| M3-11 | Designed for 1,000,000+ meters: sizing model and load test | 12 | Target proposed (N, H owner decisions); staged benchmark PASS; 1,000,000-meter run BLOCKED on hardware | n/a | [PF](evidence/phase-f-2026-12-21.md) WP-07; [sizing-model.md](../technical/sizing-model.md) |

## M4 — Frontend

| ID | Criterion | Decision | Local | CI | Evidence |
|---|---|---|---|---|---|
| M4-01 | Vue 3, TypeScript, Vite, Pinia, PrimeVue: type check, lint, Vitest, build | 19 | PASS, Vitest 199/199 | PASS (frontend job) | FU §1–2 |
| M4-02 | Advansys Light theme and Manrope | 19 | PASS | n/a | REL §3; `evidence/screenshots/overview-dashboard-en.png` |
| M4-03 | ECharts with units, missing vs zero | 20 | PASS | n/a | FU §5 |
| M4-04 | All 23 routes on the real API; Arabic and Urdu RTL on every route | 21, 24 | PASS, Playwright real API 6/6 | n/a (real API suite not in CI) | REL §3 |
| M4-05 | Native-language review of five locales recorded | 21 | BLOCKED (no reviewers named); review packet delivered, 0 missing keys | n/a | [i18n-review/summary.md](evidence/i18n-review/summary.md) |
| M4-06 | Playwright mock suite including RTL | 29 | PASS (Playwright image, `CI=true`, clean-clone tree) | FAIL on `9b5d0ac` (root cause fixed); corrected run BLOCKED on the owner push | [PF](evidence/phase-f-2026-12-21.md) WP-03 |
| M4-07 | OIDC sign-in in the browser | 22 | PASS, 1/1 | n/a | REL §4 |
| M4-08 | Roles screen lists, creates, edits and deletes roles through the API | 23 | Roles route loads on the real API: PASS. API role CRUD: PASS (`ST:U12_custom_role_changes_effective_permissions`). Create, edit and delete driven from the UI: NOT RUN (no recorded browser check) | FAIL (U12 inside the failed PostgreSQL job) | REL §3; FU §2 |
| M4-09 | Permission matrix approved | 23 | BLOCKED (Q-04) | n/a | [open-decisions.md](open-decisions.md) |

## M5 — Deployment, documents, release

| ID | Criterion | Decision | Local | CI | Evidence |
|---|---|---|---|---|---|
| M5-01 | Compose full stack healthy with demo seed | 27 | PASS (images built offline) | Compose configuration PASS | REL §2 |
| M5-02 | Compose images build from their Dockerfiles in CI and start | 27 | Local build BLOCKED (network: NuGet DNS inside Docker builds) | Job `compose-stack` written; BLOCKED on the owner push | [PF](evidence/phase-f-2026-12-21.md) WP-11 |
| M5-03 | IIS hosting on Windows Server and Windows service registration | 27 | BLOCKED (no Windows Server host; session not elevated; IIS not installed) | n/a | [PF](evidence/phase-f-2026-12-21.md) WP-11 |
| M5-04 | GitHub Actions green on the pushed commit | 28 | Both failures reproduced and fixed | FAIL on `9b5d0ac`; new run BLOCKED on the owner push | [PF](evidence/phase-f-2026-12-21.md) WP-03 |
| M5-05 | Release ZIP from a committed tree verifies by clean extraction | 01 | BLOCKED on an owner commit (the last archive records `workingTreeDirty: true`) | n/a | FU §9 |
| M5-06 | Configuration reference | 31 | PASS (file present) | n/a | [configuration-reference.md](../technical/configuration-reference.md) |
| M5-07 | Free/OSS dependencies: licence check, SBOM, inventory | 04, 32 | Licence check PASS with the SNI package listed as not open source (Q-25); SBOM and inventory updated; Oracle Q-09 | PASS on `9b5d0ac` | [PF](evidence/phase-f-2026-12-21.md) WP-05 |
| M5-08 | Seven Word documents on the template with stored contents page numbers and no update prompt | 30 | BLOCKED: Word automation on this machine cannot save; `tools/docs/update-word-fields.ps1` for an interactive run | n/a | [PF](evidence/phase-f-2026-12-21.md) WP-12 |
| M5-09 | Word font as required by the brief | 30 | PASS: all seven generated documents name Aptos in theme, styles, headers and footers (Q-24 resolved) | 2026-12-21 | [PF](evidence/phase-f-2026-12-21.md) owner-brief follow-up |
| M5-10 | Publish document from the SA to the manager | 30 | PASS (file present) | n/a | [publish document](../ADV-MDMS-Local-Run-and-Publish-Pack.md) |
