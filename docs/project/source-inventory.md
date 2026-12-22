# Source inventory

Last updated: 2026-12-10 (session 1). Reference files are confidential: they are staged locally in
`reference/` (git-ignored) and are never committed, uploaded or quoted beyond what traceability needs.

## Precedence (from the engagement brief)

1. Manager's agreed decisions (architecture, delivery).
2. Original MDMS SRS v0.3 (functional scope, acceptance); original HTML simulator (its agreed behaviour).
3. ADR-014 (10 Dec) supersedes EF Core, Dapper and ORM migrations in the older M1 document. Generated SQL owns the schema.
4. Architecture doc → logical model and flows; Technical doc → API, settings, later design decisions;
   HES guide → simulator scenarios; User Guide and Training → operator workflows; Test plan → acceptance scenarios.
5. Release Notes and Delivery Status describe a **different build**: none of their pass counts, benchmarks,
   feature counts, screenshots or completion claims are evidence for this implementation.

## Primary sources — status

| Expected source | Status | Consequence |
|---|---|---|
| `reference/manager-decisions.md` (32 agreed decisions) | **SUPPLIED 2026-12-13 as a checklist**, saved verbatim to `reference/manager-decisions-checklist.md` (MDC) | Decisions MDMS-01…32 are traced individually in requirements-traceability.md §1 and audited in audit-2026-12-13.md. The checklist states each decision's required evidence; it does not replace the SRS. |
| MDMS SRS v0.3 (6 Dec 2026) | **MISSING** | 37 requirement IDs and titles are known only from secondary documents (Test Plan §8, Architecture doc §4.4). Wording, priority and acceptance criteria cannot be confirmed. SRS sections cited by secondary docs (2.3 user classes, 5.2 retention, 6 interfaces, OD-07, OD-09, OD-11) are unread. |
| Original HTML simulator | **MISSING** | The ten defect types and VEE rule list are known only from the HES Simulator Guide §5 and Architecture doc §3.4. Channel codes, defect parameters and expected outcomes cannot be confirmed (Q-03, Q-07). |
| `Advansys_Document_Template_Sample.docx` | **MISSING** under this name | 2026-12-21: the SA supplied `AIS Template (1).docx`, which is in the repository root. `tools/docs/build_word.py` generates the seven Word documents in `docs/word/` on it (Q-02 resolved). Its fonts are Helvetica Neue; the brief names Aptos. |

### 2026-12-21: decision brief supplied as email text

The SA pasted the manager's email with the 32 agreed decisions and the branding line: "Advansys Light (navy #092055,
royal #2050F0, cyan #00C0E0, grey #EFEFEF); Aptos in documents, Manrope in the app. Word template:
Advansys_Document_Template_Sample.docx." Its 32 topics are the decisions traced as MDMS-01…32 in `requirements-traceability.md` §1.
Consequences: Q-24 (Word font) is answered with **Aptos**; decision 22 reads "SSO via OpenID Connect (Keycloak default,
Entra/ADFS compatible)".

The same day the SA also copied the eleven secondary documents listed below into the `docs/` root
(`docs/ADV-MDMS-*.docx`, `docs/ADV-MDMS-Training.pptx`, dated 10 Dec 2026, untracked). They are the **prior build's**
documents, identical in role to the copies in `reference/generated-docs/`: requirements input only, never evidence.
The deliverables of this build are generated into `docs/word/` by `tools/docs/build_word.py`.

## Secondary sources — staged in `reference/generated-docs/` (copied from ~/Downloads, 10 Dec 2026)

Text extracted with `tools/docs/extract_office_text.py` (stdlib zip/XML; headings, paragraphs, tables)
into `reference/_extracted/`. Images and diagrams inside the documents were **not** interpreted (counts below).

| File | Doc ID / version | Images | Used for | Notes |
|---|---|---|---|---|
| ADV-MDMS-M1-Architecture-and-Database-Design.docx | ADV-MDMS-M1-001 v1.0 for review, 9 Dec 2026 | 19 | Logical model (App. B data dictionary, 52 tables), schemas/roles §4.1, conventions §4.2, partitioning §4.5, flows §3.4, threat model §6 | Superseded on data access by ADR-014. Sign-off table: all Pending. |
| ADV-MDMS-Technical-Documentation.docx | — | — | §1.3 changes since M1 (ADO.NET, PBKDF2, refresh tokens, per-process audit chain, SECURITY DEFINER partitions), §6 security design, §7 settings | Describes the prior build; design decisions are inputs, its measurements are not evidence. States "twenty permissions" — the prior API reference lists 19 (Q-04). |
| ADV-MDMS-HES-Simulator-Guide.docx | ADV-MDMS-HS-001 v1.0 | 5 | Ten defect types §5, scenarios §6, settings §7 (seed 20261206, 1,400 E + 600 W, EM100001/WM200001), API §8, CLI §9 | §11 verification figures are from the prior build — not evidence. |
| ADV-MDMS-User-Guide.docx | — | — | Six roles and their work §1.5; operator workflows | Screenshots belong to the prior build. |
| ADV-MDMS-Training.pptx | — | — | Operator workflows | |
| ADV-MDMS-Test-Plan-and-Report.docx | — | — | §8 traceability (37 SRS IDs with titles), §9 UAT scripts U-01..U-14 | §3–5 results are from the prior build — not evidence. |
| ADV-MDMS-System-Requirements.docx | ADV-MDMS-SYS-001 v1.0 | 3 | Sizing basis and hardware/software planning estimates | Planning estimates only. |
| ADV-MDMS-Installation-and-Operations-Guide.docx | — | — | Deployment topics (M5) | |
| ADV-MDMS-Handover-Pack.docx | — | — | Handover structure (M5) | Draft terms. |
| ADV-MDMS-Release-Notes.docx | — | — | **Not used as evidence** (different build) | |
| ADV-MDMS-Delivery-Status.docx | — | — | **Not used as evidence** (different build) | |

## Prior-build archive (secondary, different build context)

`~/Downloads/Advansys-MDMS-1.0.0.zip` (564 entries). Only its Markdown documentation was extracted to
`reference/prior-build/` (ADR-001…ADR-014, data dictionary, API reference, guides). **No code was copied.**
Used for: ADR-014 text (explicitly given precedence by the brief) and the permission catalogue (19 codes).

## Local tooling found (10 Dec 2026)

| Tool | Version | Notes |
|---|---|---|
| .NET SDK | 10.0.300 | |
| Node.js / npm | 24.13.0 / 11.6.2 | Not yet used (frontend is M4) |
| Docker Desktop | 29.10.1 (WSL2) | Images present: postgres:16-alpine, postgres:latest, mssql/server 2022 and 2025 |
| Python | 3.14.3 | The Windows Store alias may shadow it; use the full interpreter path if `python` fails |
| git | 2.52.0 | |
| psql, sqlcmd, pandoc, Java | not installed | Not installed system-wide by design |
| Oracle Database | not available | Oracle execution NOT RUN |
