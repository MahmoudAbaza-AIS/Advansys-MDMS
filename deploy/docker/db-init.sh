#!/bin/sh
# Idempotent PostgreSQL initialization for the Compose stack.
#   1. dbtool check: generated scripts must match the model.
#   2. If mdm.schema_version is absent, dbtool init installs the generated scripts and creates runtime logins.
#      If it exists, installation is skipped (dbtool refuses to reinstall; upgrades are Q-21).
#   3. Runtime login passwords are aligned with the environment so the applications can connect.
#   4. dbtool verify must pass.
# Connection settings come from PGHOST, PGPORT, PGDATABASE, PGUSER and PGPASSWORD.
set -eu

root=/src
tool="dotnet /opt/dbtool/Advansys.Mdms.DbTool.dll"
: "${PGHOST:?}" "${PGDATABASE:?}" "${PGUSER:?}" "${PGPASSWORD:?}"
for name in MDMS_APP_DB_PASSWORD MDMS_HES_DB_PASSWORD MDMS_REPORT_DB_PASSWORD; do
  eval "value=\${$name:-}"
  if [ -z "$value" ]; then
    echo "ERROR: $name is not set. Runtime logins need passwords from deploy/.env." >&2
    exit 1
  fi
done

cs="Host=${PGHOST};Port=${PGPORT:-5432};Database=${PGDATABASE};Username=${PGUSER};Password='$(printf '%s' "$PGPASSWORD" | sed "s/'/''/g")'"

echo "== dbtool check"
$tool check --root "$root"

installed=$(psql -X -At -v ON_ERROR_STOP=1 -c "SELECT CASE WHEN to_regclass('mdm.schema_version') IS NULL THEN 'no' ELSE 'yes' END")
if [ "$installed" = "yes" ]; then
  echo "== existing MDMS installation found; installation skipped"
  psql -X -At -v ON_ERROR_STOP=1 -c "SELECT 'installed model ' || model_version || ', script hash ' || left(script_hash, 12) FROM mdm.schema_version ORDER BY version_no DESC LIMIT 1"
else
  echo "== dbtool init (empty database)"
  $tool init --root "$root" --connection "$cs"
fi

echo "== runtime logins"
ensure_login() {
  login="$1"; role="$2"; password="$3"
  psql -X -q -v ON_ERROR_STOP=1 -v login="$login" -v role="$role" -v pw="$password" <<'SQL'
SELECT CASE WHEN EXISTS (SELECT 1 FROM pg_roles WHERE rolname = :'login')
  THEN format('ALTER ROLE %I LOGIN PASSWORD %L', :'login', :'pw')
  ELSE format('CREATE ROLE %I LOGIN PASSWORD %L', :'login', :'pw') END
\gexec
SELECT format('GRANT %I TO %I', :'role', :'login')
\gexec
SQL
  echo "   $login -> $role"
}
ensure_login mdms_app mdm_app "$MDMS_APP_DB_PASSWORD"
ensure_login mdms_hes hes_writer "$MDMS_HES_DB_PASSWORD"
ensure_login mdms_report mdm_reader "$MDMS_REPORT_DB_PASSWORD"

echo "== dbtool verify"
$tool verify --root "$root" --connection "$cs"
echo "Database initialization completed."
