# Frontend requirements traceability

Last updated: 2026-12-13 (frontend session 1). Sources: engagement brief, User Guide (secondary),
HES Simulator Guide (secondary), Test Plan U-01–U-15 (secondary), DB seed permissions (this build),
prior-build API appendix (candidate only), root `index.html` prototype (workflow discovery only).

Manager decisions file and SRS v0.3 are **MISSING** (Q-01). Permission matrix origin remains **PROPOSED** (Q-04).

Legend — disposition: **implement** | **fixture** | **confirm** | **out-of-scope**.
Status — **not started** | **in progress** | **partial** | **done (mock)** | **blocked**.

## Prototype screen map (`index.html`)

| Prototype route | Mission UI path | Disposition | Notes / discrepancy |
|---|---|---|---|
| `dashboard` | `/dashboard` | implement | Align tiles to User Guide §2 |
| `search` | (not in mission routes) | confirm | Global search; omit until API confirms |
| `devices` | `/master/meters` | implement | Prototype lacks Accounts; mission has Accounts |
| `service-points` | `/master/service-points` | implement | |
| `installations` | (under meter/SP detail) | implement | Mission embeds in meter/SP flows |
| `configurations` | `/master/configurations` | confirm | Prior API has `/configs`; seed allows `md.edit` |
| (none) | `/master/accounts` | implement | Mission + User Guide §3.1; prototype missing |
| (none) | `/master/imports` | implement | User Guide §3.4; prior API `/imports` |
| `ingestion` | `/ingestion` | implement | |
| `measurements` | `/measurements` | implement | |
| `exceptions` | `/exceptions` | implement | |
| `vee-rules` | `/vee/rule-sets` | implement | Naming differs from prototype |
| `usage` | `/usage`, `/billing/delivery` | implement | Prototype combines usage & billing |
| `interfaces` | `/operations` | implement | Mission: operations health/messages |
| `reports` | `/reports` | implement | |
| `users` | `/admin/users`, `/admin/roles` | implement | Split per mission |
| `audit` | `/audit` | implement | |
| `traceability` | — | out-of-scope | Prototype demo meta; not an operator screen |
| `setup` | `/admin/settings` | implement | |
| (embedded feed UI) | `hes-simulator/ui/` | implement | Separate app; not MDMS routes |

## Capability catalogue (this build seed — 19 codes, PROPOSED grants)

`md.edit`, `inst.edit`, `import.run`, `meas.edit`, `ing.reprocess`, `exc.work`, `exc.assign`,
`vee.config`, `event.ack`, `cmd.request`, `cmd.approve`, `usage.run`, `out.send`, `report.view`,
`audit.view`, `pii.view`, `admin.users`, `admin.roles`, `admin.settings`.

Prototype PERMS omit `import.run`, `event.ack`, `cmd.*`, `report.view`, `admin.*` split, and use `pii` / `admin` / `audit` / `ing.run` — **do not use prototype codes**.

## Feature matrix (increment tracking)

| Feature | Source | Route | Capability | API (candidate / verified) | Acceptance | Status |
|---|---|---|---|---|---|---|
| Sign-in / session | Tech doc §6.1 (secondary); prior API auth | `/sign-in`, `/auth/callback` | none / signed-in | Candidate: `/api/v1/auth/*`. Verified this build: **none** (API scaffold = health only) | Auth modes Jwt/Oidc/None | **partial** — mock Jwt + demo switch |
| Profile | User Guide | `/profile` | signed-in | Candidate: `GET /auth/me`, `PUT /auth/locale` | Locale + TZ display | **partial** — mock |
| Forbidden / 404 | Brief a11y | `/forbidden`, catch-all | — | — | Correct deep-link state | **done (mock)** |
| Dashboard | User Guide §2 | `/dashboard` | signed-in (`report.view` optional) | Candidate: `GET /dashboard` | U-backlog tiles; drill links | **done (mock)** |
| Ingestion list | User Guide §4.1 | `/ingestion` | signed-in; reprocess=`ing.reprocess` | Candidate: `GET /ingestion/imd`, `POST /ingestion/reprocess` | Filter/list/error recovery | **done (mock)** |
| Measurements | User Guide §5 | `/measurements` | `meas.edit` for mutations | Candidate: `/measurements*` | U-edit/history | **not started** |
| Exceptions | User Guide §4.2 | `/exceptions` | `exc.work`, `exc.assign` | Candidate: `/exceptions*` | U-estimation | **not started** |
| Master data / imports | User Guide §3 | `/master/*` | `md.edit`, `inst.edit`, `import.run` | Candidate: accounts/SP/devices/imports | U-01–U-install | **not started** |
| VEE rule sets | Arch §3.4; rules DEV…SUM | `/vee/rule-sets` | `vee.config` | Candidate: `/vee/rule-sets*` | U-trial/activate | **not started** |
| Events / commands | User Guide §6 | `/events`, `/commands` | `event.ack`, `cmd.request`, `cmd.approve` | Candidate: `/events`, `/commands*` | U-two-person approval | **not started** |
| Usage / billing | User Guide | `/usage`, `/billing/delivery` | `usage.run`, `out.send` | Candidate: `/usage*`, `/outbox*` | U-billing retry | **not started** |
| Reports | User Guide; prior API reports | `/reports` | `report.view` | Candidate: `/reports/*` | U-Unicode export | **not started** |
| Admin / audit / ops | User Guide §8 | `/admin/*`, `/audit`, `/operations` | `admin.*`, `audit.view` | Candidate: `/admin/*` | U-roles/audit | **not started** |
| HES simulator UI | HES Guide §4–§8 | separate host | simulator API key | Candidate sim: `/status`, `/start`, … | Ten defects listed below | **not started** |
| Locales (6) + RTL | Brief; User Guide | app-wide | — | Locale codes: confirm vs backend | U-languages | **partial** — scaffolds |
| A11y WCAG 2.2 AA | Brief | app-wide | — | — | Keyboard + automated | **partial** — shell/skip link |

## HES simulator — ten defect types (HES Guide §5)

| # | Defect | MDMS catch |
|---|---|---|
| 1 | Missing intervals | MISS |
| 2 | Spike | SPK |
| 3 | Negative value | NEG |
| 4 | Zero day | ZERO |
| 5 | Wrong unit | UOM |
| 6 | Duplicate message | DUPLICATE / new version |
| 7 | Malformed payload | CNT, DEV |
| 8 | Unknown meter | DEV |
| 9 | Register decrease | REG |
| 10 | Register/interval mismatch | SUM |

VEE reference codes (Architecture / mission): DEV, INST, UOM, CNT, NEG, SPK, MISS, ZERO, HILO, REG, SUM — **not** the same list as the ten defects.

## UAT U-01–U-15

Mapped in Test Plan (secondary). Playwright projects planned (mock vs real). Status this session: **NOT RUN**.
