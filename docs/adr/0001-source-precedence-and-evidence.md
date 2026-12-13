# ADR-0001 Source precedence and evidence rules

Status: Accepted · Date: 2026-12-10

## Context
The repository starts empty. Supplied references are AI-generated deliverables of a different build. The
manager decisions, SRS v0.3, original HTML simulator and Word template are missing (source-inventory.md).

## Decision
- Precedence: manager decisions → SRS v0.3 / original simulator → ADR-014 (data access) → generated guides by topic.
- Requirements derived only from secondary documents are labelled *secondary* in the traceability matrix.
- Evidence is only what this build executes. Verification uses PASS, FAIL, BLOCKED, NOT RUN. A check that was
  written but not run is NOT RUN. Pass counts, benchmarks or screenshots from the references are never reused.
- Undecided items with public-contract, schema, security or billing impact are logged (open-decisions.md) and
  implemented as reversible, labelled proposals — never presented as agreed.
- Confidential references stay in git-ignored `reference/`.

## Consequences
Traceability shows gaps honestly; some acceptance wording must be revisited when the primary sources arrive.
