# Advansys MDMS user guide

Status: **draft**. Describes the screens and roles implemented in the working tree of this build on 2026-12-21.
Screen names follow the English interface text in `frontend/src/shared/i18n/locales/en.json`; routes are defined in
`frontend/src/router/routes.ts`; sidebar visibility follows `frontend/src/router/navigation.ts`.

The role-to-permission matrix described here is **proposed** and not approved (Q-04). Every seeded grant has
`origin = PROPOSED`. Administrators can change grants; changes are recorded with origin `ADMIN`.

## 1. Signing in

Open the web application. In the Compose stack it is at `http://localhost:8088`; the Vite development server uses
`http://localhost:5173`.

The sign-in page depends on the authentication mode configured on the API (`Mdms:Auth:Mode`):

| Mode | Sign-in |
|---|---|
| `Jwt` (default) | Enter user name and password. Five failed attempts lock the account for 15 minutes; an administrator can unlock it on the **Users** screen. |
| `Oidc` | Choose **Sign in with single sign-on**. The browser goes to the organisation's identity provider and returns to `/auth/callback`. A user who signs in through single sign-on for the first time is created without roles; an administrator assigns roles on the **Users** screen. |
| `None` | Demonstration only: no sign-in is required and requests run as the configured demo user. This mode is refused in Production. |

Users are created by an administrator. The first administrator is created with the `create-admin` command or the
Compose `admin-bootstrap` service (see the [startup guide](deployment/startup-guide.md)). Demo users `ops`, `ops2`,
`dqa`, `bil`, `int` and `aud` exist only where demo seeding was run.

The **Profile** screen (`/profile`) shows the signed-in user, preferred language, time zone, roles and effective
permissions. It states that password change is not available for this identity. An administrator can set a new
password for a local user on the **Users** screen. The API also has `POST /api/v1/auth/password`, which the
profile screen does not call. The language selector offers English, Arabic, French, Simplified Chinese, Spanish and
Urdu. Arabic and Urdu are displayed right to left.

## 2. Roles

| Code | Name | Purpose in the seed description |
|---|---|---|
| OPS | Metering Operations | Master data, installations, events, commands and their approval, imports |
| DQA | Data Quality Analyst | Exceptions, editing and estimating values |
| BIL | Billing / Downstream Consumer | Usage calculation and delivery to billing |
| INT | Integration / Support Operator | Ingestion monitor, reprocessing, interface health |
| AUD | Auditor / Read-only | Reports and the audit log |
| ADM | MDMS Administrator | Everything, plus users, roles and settings |

### Proposed permission matrix (Q-04)

Seeded in `database/generated/postgresql/05_seed_reference.sql`. The **Roles** screen shows the same matrix with the
origin of each grant.

| Permission | Description | OPS | DQA | BIL | INT | AUD | ADM |
|---|---|---|---|---|---|---|---|
| `md.view` | View accounts, service points, devices, installations and configurations | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| `md.edit` | Create and change accounts, service points, devices and configurations | ✓ | | | | | ✓ |
| `inst.edit` | Install, remove and exchange meters | ✓ | | | | | ✓ |
| `import.run` | Run master-data imports and download templates | ✓ | | | ✓ | | ✓ |
| `sync.write` | Push master data through the REST synchronisation interface (IF-03) | | | | ✓ | | ✓ |
| `ing.view` | View the ingestion monitor, landing messages and interface log | | ✓ | | ✓ | ✓ | ✓ |
| `ing.reprocess` | Reprocess landing messages and IMD | | | | ✓ | | ✓ |
| `meas.view` | View measurement days, intervals, registers and their history | ✓ | ✓ | ✓ | | ✓ | ✓ |
| `meas.edit` | Edit and estimate interval and register values | | ✓ | | | | ✓ |
| `exc.view` | View VEE exceptions | | ✓ | | | ✓ | ✓ |
| `exc.work` | Work on VEE exceptions | | ✓ | | | | ✓ |
| `exc.assign` | Assign VEE exceptions | | ✓ | | | | ✓ |
| `vee.view` | View VEE rule sets | | ✓ | | | ✓ | ✓ |
| `vee.config` | Create, try and activate VEE rule set drafts | | ✓ | | | | ✓ |
| `event.view` | View device events | ✓ | | | ✓ | ✓ | ✓ |
| `event.ack` | Acknowledge device events | ✓ | | | | | ✓ |
| `cmd.view` | View simulated remote commands | ✓ | | | ✓ | ✓ | ✓ |
| `cmd.request` | Request simulated remote commands | ✓ | | | | | ✓ |
| `cmd.approve` | Approve or reject simulated remote commands requested by another user | ✓ | | | | | ✓ |
| `usage.view` | View usage transactions, determinants and the billing outbox | | | ✓ | ✓ | ✓ | ✓ |
| `usage.run` | Calculate usage and billing determinants | | | ✓ | | | ✓ |
| `out.send` | Queue, resend or cancel deliveries to billing | | | ✓ | | | ✓ |
| `report.view` | View dashboards and reports and export them | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| `audit.view` | View and verify the audit log | | | | | ✓ | ✓ |
| `pii.view` | See unmasked personal data | | | | | | ✓ |
| `admin.users` | Manage users | | | | | | ✓ |
| `admin.roles` | Manage roles and permission grants | | | | | | ✓ |
| `admin.settings` | Change run-time settings, retention policies and archives | | | | | | ✓ |

The sidebar hides a module when the user lacks the permission that its screen reads. The API checks permissions on
every request, so an action without permission is refused with HTTP 403. Customer names and addresses are masked
for users without `pii.view`.

## 3. Screens

### Overview

| Screen | Route | What you can do |
|---|---|---|
| Dashboard | `/dashboard` | See D-1 final collection for electricity and water, open exceptions, held measurements, first-pass VEE, billing deliveries, 30-day consumption charts, open exceptions by rule, D-1 final by district and recent activity (recent activity needs `audit.view`). In demo and test builds connected to the HES simulator, the **HES feed** panel can start and stop the feed, send messages and change defect injection. |
| 360° search | `/search` | Find meters, service points, accounts, exceptions, initial measurement data, usage transactions and interface messages. At least 2 characters. Customer names and addresses are searchable only with `pii.view`. The header search box opens the same search. |

### Master data

| Screen | Route | What you can do |
|---|---|---|
| Meters | `/master/meters` | List electricity and water meters with configuration and installation status; open a meter; create or edit meters (`md.edit`). |
| Service points | `/master/service-points` | Supply locations with district, tariff and account. Customer details need `pii.view`. |
| Installations | `/master/installations` | Install, remove and exchange events with effective dates (`inst.edit`). Each day uses the meter installed on that day. |
| Configurations | `/master/configurations` | Device configurations `ELEC-1P`, `ELEC-3P` and `WATER` with their channels, units and interval lengths. Channel codes are placeholders pending Q-03. |
| Accounts | `/master/accounts` | Customer accounts linked to service points. Customer details are masked without `pii.view`. |
| Imports | `/master/imports` | Download a CSV or XLSX template and import accounts, service points, meters or installations from a CSV or XLSX file of up to 10 MB (`import.run`). The result shows created, updated, unchanged and failed rows, with row number, field and message for each error. Re-importing the same rows changes nothing. Import history is listed. |

### Measurement data

| Screen | Route | What you can do |
|---|---|---|
| Ingestion | `/ingestion` | Tabs: **Live feed**, **Upload file**, **Compose message** and **Initial measurement data**. See today's accepted, rejected, duplicate and held messages and the message log. Open a message or IMD to see the raw payload, processing history and exceptions. Reprocess messages in error (`ing.reprocess`). Upload and compose send messages through the HES simulator and work only in demo and test environments (Q-17). |
| Measurements | `/measurements` | List validated, estimated, edited and held channel-days. Open a day to see intervals with quality markers, original values and change history. Edit values with a reason, estimate missing or invalid intervals (linear interpolation, historical average or load profile), accept a held day as it is, or reject data with a reason (`meas.edit`). |
| Exceptions | `/exceptions` | Review VEE findings. Errors hold the data until resolved; warnings pass and can be waived. Filter active, all or assigned to me. Assign selected exceptions (`exc.assign`). Actions: start, comment, resolve, waive, close and reopen (`exc.work`). Resolutions: estimated, edited, accepted, no action, rejected, reprocessed and rejected at source. |
| VEE rules | `/vee/rule-sets` | View rules in execution order. Create a draft, change rules, try the draft on sample data, activate it with a reason, or delete a draft (`vee.config`). Data keeps the rule-set version it was validated with. Rule order and parameters are proposed (Q-07); see [VEE and ingestion rules](technical/vee-and-ingestion-rules.md). |
| Device events | `/events` | Alarms and events reported by meters, such as outage, tamper, cover open and leak. Acknowledge critical and warning events (`event.ack`). |
| Remote commands | `/commands` | Request simulated commands: on-demand read, disconnect, reconnect and time synchronisation (`cmd.request`). Disconnect and reconnect need approval by a second person (`cmd.approve`); approving your own request is refused. Reject or cancel commands. Commands run against the HES simulator only. |

### Downstream

| Screen | Route | What you can do |
|---|---|---|
| Usage & billing | `/usage` | Request a usage calculation for service points and a period (`usage.run`). The worker calculates it. Review determinants, eligibility and issues. Queue eligible transactions for billing (`out.send`). A recalculated version of an already delivered period is blocked while `billing.redeliver_corrections` is `false` (proposed, Q-06). |
| Billing delivery | `/billing/delivery` | Outbox deliveries with status, attempts, last error, acknowledgement and next attempt. Retry failed or dead deliveries individually or together (`out.send`). A retry keeps the same idempotency key. |
| Interfaces | `/operations` | Interfaces IF-01 to IF-05 with direction, protocol and activity in the last 24 hours, and the log of interface messages. Run a demonstration IF-03 master-data synchronisation from an editable JSON message (`sync.write`). |
| Reports | `/reports` | Data completeness, exception summary and ageing, estimated and edited data, meter inventory, consumption by district and interface activity, with charts and CSV export. The report definitions are to be confirmed. |

### Administration

| Screen | Route | What you can do |
|---|---|---|
| Users | `/admin/users` | Add and edit users, assign roles, activate or deactivate, unlock locked sign-ins, choose local or single sign-on (`admin.users`). Passwords need at least 10 characters with an upper-case letter, a lower-case letter and a digit. You cannot deactivate your own account. |
| Roles | `/admin/roles` | View and edit roles and their permissions, create custom roles and delete unused custom roles (`admin.roles`). System roles cannot be deleted. The matrix shows grants marked PROPOSED (Q-04). |
| Audit log | `/audit` | Security and change events with before and after values. Filter by user, action, record type and record ID. Verify the hash chain. Export to CSV (`audit.view`). |
| Traceability | `/traceability` | Requirements traceability as recorded in the project traceability document on 2026-12-13. The page states that statuses reflect that snapshot (`audit.view`). |
| Settings | `/admin/settings` | Business date, display time zone, rows per page, application settings, retention policies and background jobs (`admin.settings`). Retention periods are undecided (Q-05); a policy stays disabled until a period is set, and data is archived before it is dropped. Changing the business date is not supported (Q-16). |

Other pages: `/forbidden` when a page needs a permission you do not have, and a page-not-found screen for unknown
addresses.

## 4. Common tasks

### Resolve a held measurement

1. Open **Exceptions** and select an open exception, or open the day on **Measurements**.
2. Review the intervals and the rule that raised the exception.
3. Choose one of: estimate missing intervals, edit values with a reason, accept the day as it is, reject the data
   with a reason, or reprocess the landing message.
4. Mark the exception resolved. Close it when the work is complete.

### Calculate and deliver usage

1. On **Usage & billing**, request a calculation for the period.
2. Wait for the worker to finish the request, then review held transactions and their issues.
3. Queue eligible transactions.
4. Follow delivery on **Billing delivery**. Retry failed deliveries when the receiver is available again.

### Approve a disconnect or reconnect command

1. A user requests the command on **Remote commands**. It waits in `PENDING_APPROVAL`.
2. A different user with `cmd.approve` approves or rejects it.
3. The worker sends approved commands to the simulator, which records the result. Unapproved or undispatched
   commands expire after `command.expiry_minutes` (60 by default).

## 5. Open items that affect users

- Q-04: role-to-permission matrix proposed.
- Q-05: retention periods undecided.
- Q-06: billing contract proposed.
- Q-07: VEE rule precedence and parameters proposed.
- Q-16: business date override.
- Q-17: manual upload of meter readings through the simulator.
- Q-19: permission for HES simulator controls.
- SRS v0.3 is missing (Q-01).
