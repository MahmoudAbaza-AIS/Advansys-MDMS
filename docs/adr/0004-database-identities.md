# ADR-0004 Least-privilege database identities and masked reporting views

Status: Accepted · Date: 2026-12-10

## Decision
| Identity | Login (default) | Role | Rights |
|---|---|---|---|
| Setup | `mdms_setup` (Compose) | owner | Owns schemas and functions; runs installation; never used at run time |
| API and worker | `mdms_app` | `mdm_app` | mdm: SELECT/INSERT/UPDATE, DELETE only where the model allows (not measurements, landing, users); SELECT only on `schema_version`; hes: SELECT/INSERT/UPDATE; EXECUTE both partition functions |
| HES / simulator | `mdms_hes` | `hes_writer` | hes: SELECT/INSERT/UPDATE; no mdm access; EXECUTE `hes.ensure_partitions` |
| Reporting | `mdms_report` | `mdm_reader` | SELECT on non-personal mdm tables; personal-data tables only through generated `mdm.v_*` views (PII as NULL, secrets omitted); no hes |

- Roles are generated from the model (`ReaderAccess`, `Sensitivity`, `AppReadOnly`, `NoAppDelete`). Logins are
  created by `dbtool init` from environment variables, never from committed files.
- Partition creation uses SECURITY DEFINER functions with a fixed `search_path` and an advisory lock, so writers
  can create back-dated partitions without owner rights. EXECUTE is revoked from PUBLIC.
- Enforcement is verified by logging in as each login in integration tests, not only by catalog checks.

## Consequences
PostgreSQL roles are cluster-wide (Q-11). Application-level permissions (six SRS roles) are a separate layer,
enforced in the backend (M3).
