# Open decisions, questions and assumptions

IDs `Q-xx` belong to this build's decision log. `OD-xx` are **SRS** open-decision IDs as cited by the
secondary documents (the SRS itself is missing). Assumptions `A-xx` are reversible choices made to keep
building; each names how to reverse it.

## Questions needing an owner's decision

| ID | Question | Why it matters | Current handling (reversible) | Blocks | Status |
|---|---|---|---|---|---|
| Q-01 | Please supply the original **SRS v0.3** and the original **HTML simulator**. | SRS wording/acceptance cannot be traced (the 32 manager decisions are now traced); VEE and defect behaviour cannot be confirmed. | Engagement-brief §2 rules traced as AR-xx; SRS IDs traced from secondary docs and labelled *secondary*. | Full traceability; M2/M3 acceptance wording | PARTLY RESOLVED: manager decisions supplied 2026-12-13 (MDC); SRS v0.3 and HTML simulator still missing |
| Q-02 | Is `~/Downloads/AIS Template.docx` the Advansys Word template (`Advansys_Document_Template_Sample.docx`)? | Word deliverables must use the official template. | Not used. Word outputs will be labelled DRAFT – template compliance open. | M5 Word deliverables | OPEN |
| Q-03 | Device configurations and channel codes (e.g. `E_AI`, `E_RI`, `E_AI_REG`, `W_VOL`, `W_VOL_REG`). | Public data contract between HES landing and MDMS; seeds and simulator depend on it. | A-03 placeholders seeded. Change = model edit + regenerate. | M2 contract freeze | OPEN |
| Q-04 | Role→permission matrix for the six SRS roles; permission catalogue (secondary docs disagree: "twenty" vs 19 listed). | Security model. | 19 permissions seeded; matrix seeded with `origin = PROPOSED` (derived from User Guide §1.5 role descriptions); admin-editable. Verifier checks every seeded grant is PROPOSED. | Security sign-off | OPEN |
| Q-05 | Retention periods per table (SRS OD-09). | Destructive operation; storage sizing. | `retention_policy.keep_days` NULL, `is_enabled = false`; CHECK forbids enabling without a period; archive-before-drop flag on. No drop job exists yet. | Retention job (M1 completion) | OPEN |
| Q-06 | Billing contract (SRS OD-07): payload, transport, idempotency semantics, acknowledgement. | Public contract; billing effects. | Not designed yet. The mock will implement an Advansys-defined **test** contract, labelled as such. | M3 billing | OPEN |
| Q-07 | VEE rule precedence, parameters (spike factor, gap limits, high/low thresholds) and expected outcome per defect. | Functional correctness; acceptance. | Only rule names/order from Architecture doc §3.4 and Simulator Guide §5 are known. Will be configurable and seeded as PROPOSED. | M3 VEE acceptance | OPEN |
| Q-08 | Milestone sign-off: who signs (Architecture doc lists Business Owner, PM, Solution Architect, DBA, Security Officer – all Pending) and what evidence is required. | Gate criteria. | Each milestone gate records evidence in status.md; no sign-off claimed. | Gate closure | OPEN |
| Q-09 | Supported Oracle variant (EE + Partitioning option vs non-partitioned) and SQL Server edition. | Paid options; licensing is a separate decision. | Both Oracle variants generated; no paid option assumed in tests. SQL Server Developer edition (free, non-production) approved by the owner on 2026-12-13 for local smoke tests only. | Provider support statement | OPEN |
| Q-10 | Time-zone data on target hosts. | Local day boundaries depend on OS/ICU tz data containing Egypt's 2023 DST reinstatement. | Verified on the dev Windows 11 host (tests PASS). Must be re-verified on each target (Windows Server/IIS and Linux containers). | Deployment verification | OPEN |
| Q-11 | PostgreSQL role names on shared clusters. | Roles/logins are cluster-wide; two MDMS databases on one cluster share `mdm_app` etc. | Fixed names; documented. Prefixing is a generator change. | Shared-cluster deployments | OPEN |
| Q-12 | Legacy data migration scope (SRS OD-11). | Scope. | Not started. | M2/M3 migration tool | OPEN |
| Q-13 | Which ODBC driver/database pair(s) to certify. | ODBC is not proof of native parity. | Not implemented yet. Proposal: psqlODBC + PostgreSQL 16. | M3 ODBC test | OPEN |
| Q-14 | Expose API docs (`/docs`, `/openapi/v1.json`) outside Development, and behind which authentication? | Security model: the OpenAPI document reveals the full API surface. | Off by default (`ApiDocs:Enabled=false`); on in Development only (ADR-0007). | API security design (M3) | OPEN |
| Q-15 | MDMS-26 is titled "four master-data entry paths" but lists five (manual UI, CSV import, XLSX import, REST sync, HES commissioning). Which set is required? | Scope of M3/M4 master-data work and acceptance. | Plan for all five; treat CSV and XLSX as one import path with two formats until confirmed. | MDMS-26 acceptance | OPEN |

## Assumptions in effect

| ID | Assumption | Source / reason | How to reverse |
|---|---|---|---|
| A-01 | Local dev database on port 55432 (5432 is in use on the dev machine). | Environment | `MDMS_DB_PORT` in `deploy/.env` |
| A-02 | PostgreSQL 16 is the minimum supported and tested version. | System Requirements §4.3 (secondary) | Change test image in `PostgreSqlFixture.Image` |
| A-03 | Channel/config codes: `ELEC-1P`, `ELEC-3P`, `WATER`; channels as in Q-03. | Simulator Guide §2 describes channels, not codes | Edit `database/model/MdmsModel.cs`, regenerate |
| A-04 | Runtime defaults: claim batch 100, stale claim 10 min, max attempts 5. | Implementation defaults (Technical doc §4.3 mentions 10 min) | `mdm.app_setting` rows |
| A-05 | `role_permission.origin` column added (PROPOSED/CONFIRMED/ADMIN). | Needed to avoid presenting proposals as agreed | Model change |
| A-06 | `retention_policy.keep_days` is nullable (data dictionary had NOT NULL). | Retention undecided (Q-05); avoids inventing periods | Model change once Q-05 is decided |
| A-07 | `mdm.schema_version` table added (version, provider, script hash). | Schema versioning requirement in the brief | — |
| A-08 | Initial administrator account is not seeded (no default password in scripts). | Security | Bootstrap mechanism to be added in M3 |
| A-09 | Interval partitions on `mdm.interval_value` use **UTC** days; date-keyed tables use the local business date. | Architecture doc §4.5 (secondary) | Model change |
| A-10 | Single-database role names `mdm_app`, `hes_writer`, `mdm_reader`; logins `mdms_app`, `mdms_hes`, `mdms_report`; setup identity owns the schemas. | Architecture doc §4.1 roles + brief (least privilege) | Generator/installer constants |

## Decided in this build (recorded as ADRs)

See `docs/adr/`. ADR-0001 to ADR-0006 were written in session 1.
