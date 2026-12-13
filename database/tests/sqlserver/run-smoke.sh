#!/usr/bin/env bash
# SQL Server smoke test for database/generated/sqlserver.
# Needs a running disposable SQL Server container (Developer edition; starting one means accepting the
# Microsoft EULA, which requires owner approval). Example:
#   docker run -d --name mdms-mssql-smoke -e ACCEPT_EULA=Y -e MSSQL_PID=Developer \
#     -e MSSQL_SA_PASSWORD="$MDMS_MSSQL_SA_PASSWORD" -p 127.0.0.1:51433:1433 mcr.microsoft.com/mssql/server:2022-latest
# Usage: MDMS_MSSQL_SA_PASSWORD=... database/tests/sqlserver/run-smoke.sh [container] [database]
set -euo pipefail
export MSYS_NO_PATHCONV=1
container="${1:-mdms-mssql-smoke}"
db="${2:-mdms_smoke_$(date +%H%M%S)}"
: "${MDMS_MSSQL_SA_PASSWORD:?set MDMS_MSSQL_SA_PASSWORD}"
here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../../.." && pwd)"
if command -v cygpath >/dev/null; then here="$(cygpath -m "$here")"; root="$(cygpath -m "$root")"; fi   # Git Bash: docker.exe needs Windows paths

sql() { docker exec "$container" /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "$MDMS_MSSQL_SA_PASSWORD" -b "$@"; }

work="/tmp/mdms-$db"
docker exec -u 0 "$container" rm -rf "$work"
docker cp "$root/database/generated/sqlserver" "$container:$work" >/dev/null
docker cp "$here/smoke.sql" "$container:$work/smoke.sql" >/dev/null

sql -Q "CREATE DATABASE [$db]"
for f in 01_schemas_and_roles 02_tables 03_partitions 04_security 05_seed_reference; do
  sql -d "$db" -i "$work/$f.sql" >/dev/null
  echo "PASS  install $f.sql"
done
sql -d "$db" -i "$work/05_seed_reference.sql" >/dev/null
echo "PASS  05_seed_reference.sql re-run (idempotent; counts checked below)"
sql -d "$db" -i "$work/smoke.sql" -h -1 -W
echo "database: $db (left in place for inspection)"
