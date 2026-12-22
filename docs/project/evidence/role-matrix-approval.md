# Role and permission matrix: approval sheet (Q-04)

Prepared 2026-12-21 for the owner. Generated from `database/model/MdmsModel.cs` (`Permissions`, `Roles`, `ProposedMatrix`), which is the
source of the installed seed. Every grant below is stored with origin `PROPOSED` until approved. The integration test
`Permission_catalogue_and_proposed_matrix_match_model_code_and_database` checks that the model, the permission constants in the code
and the installed database hold the same 28 codes and these grants (PASS, 2026-12-21, see [phase-f-2026-12-21.md](phase-f-2026-12-21.md)).

## Roles

| Code | Name | Purpose | Grants |
|---|---|---|---|
| OPS | Metering Operations | Master data, installations, events, commands and their approval, imports. | 11 of 28 |
| DQA | Data Quality Analyst | Exceptions, editing and estimating values. | 10 of 28 |
| BIL | Billing / Downstream Consumer | Usage calculation and delivery to billing. | 6 of 28 |
| INT | Integration / Support Operator | Ingestion monitor, reprocessing, interface health. | 9 of 28 |
| AUD | Auditor / Read-only | Reports and the audit log. | 10 of 28 |
| ADM | MDMS Administrator | Everything, plus users, roles and settings. | 28 of 28 |

## Matrix

✔ = granted in the proposal. Mark changes in the last column.

| Category | Permission | What it allows | OPS | DQA | BIL | INT | AUD | ADM | Change requested |
|---|---|---|:-:|:-:|:-:|:-:|:-:|:-:|---|
| Master data | `md.view` | View accounts, service points, devices, installations and configurations. | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ | |
| Master data | `md.edit` | Create and change accounts, service points, devices and configurations. | ✔ |  |  |  |  | ✔ | |
| Master data | `inst.edit` | Install, remove and exchange meters. | ✔ |  |  |  |  | ✔ | |
| Master data | `import.run` | Run master-data imports and download templates. | ✔ |  |  | ✔ |  | ✔ | |
| Master data | `sync.write` | Push master data through the REST synchronisation interface (IF-03). |  |  |  | ✔ |  | ✔ | |
| Measurements | `ing.view` | View the ingestion monitor, landing messages and interface log. |  | ✔ |  | ✔ | ✔ | ✔ | |
| Measurements | `ing.reprocess` | Reprocess landing messages and IMD. |  |  |  | ✔ |  | ✔ | |
| Measurements | `meas.view` | View measurement days, intervals, registers and their history. | ✔ | ✔ | ✔ |  | ✔ | ✔ | |
| Measurements | `meas.edit` | Edit and estimate interval and register values. |  | ✔ |  |  |  | ✔ | |
| Exceptions | `exc.view` | View VEE exceptions. |  | ✔ |  |  | ✔ | ✔ | |
| Exceptions | `exc.work` | Work on VEE exceptions. |  | ✔ |  |  |  | ✔ | |
| Exceptions | `exc.assign` | Assign VEE exceptions. |  | ✔ |  |  |  | ✔ | |
| VEE | `vee.view` | View VEE rule sets. |  | ✔ |  |  | ✔ | ✔ | |
| VEE | `vee.config` | Create, try and activate VEE rule set drafts. |  | ✔ |  |  |  | ✔ | |
| Events and commands | `event.view` | View device events. | ✔ |  |  | ✔ | ✔ | ✔ | |
| Events and commands | `event.ack` | Acknowledge device events. | ✔ |  |  |  |  | ✔ | |
| Events and commands | `cmd.view` | View simulated remote commands. | ✔ |  |  | ✔ | ✔ | ✔ | |
| Events and commands | `cmd.request` | Request simulated remote commands. | ✔ |  |  |  |  | ✔ | |
| Events and commands | `cmd.approve` | Approve or reject simulated remote commands requested by another user. | ✔ |  |  |  |  | ✔ | |
| Usage and billing | `usage.view` | View usage transactions, determinants and the billing outbox. |  |  | ✔ | ✔ | ✔ | ✔ | |
| Usage and billing | `usage.run` | Calculate usage and billing determinants. |  |  | ✔ |  |  | ✔ | |
| Usage and billing | `out.send` | Queue, resend or cancel deliveries to billing. |  |  | ✔ |  |  | ✔ | |
| Reports | `report.view` | View dashboards and reports and export them. | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ | |
| Audit | `audit.view` | View and verify the audit log. |  |  |  |  | ✔ | ✔ | |
| Privacy | `pii.view` | See unmasked personal data. |  |  |  |  |  | ✔ | |
| Administration | `admin.users` | Manage users. |  |  |  |  |  | ✔ | |
| Administration | `admin.roles` | Manage roles and permission grants. |  |  |  |  |  | ✔ | |
| Administration | `admin.settings` | Change run-time settings, retention policies and archives. |  |  |  |  |  | ✔ | |

## Points to decide

1. `cmd.approve` is held only by OPS (and ADM). The four-eyes rule is enforced in code: a requester cannot approve their own command.
2. `pii.view` (unmasked customer data) is held only by ADM. OPS, DQA and BIL see masked names.
3. AUD is read-only and holds `audit.view`. It does not hold `pii.view`.
4. INT holds `sync.write` (REST master-data synchronisation) and `import.run`. OPS also holds `import.run`.
5. ADM holds all 28 permissions. Roles can be edited later on the Roles screen; edits are audited and stored with origin `ADMIN`.
6. Q-19 (simulator controls in the UI) proposes `ing.reprocess` (INT and ADM).

## Approval

| Decision | Name | Date | Signature |
|---|---|---|---|
| Approved as proposed / Approved with the changes marked above / Not approved | | | |

After approval the grants are re-seeded with origin `CONFIRMED` (model change, `dbtool generate`), and Q-04 is closed in `open-decisions.md`.
