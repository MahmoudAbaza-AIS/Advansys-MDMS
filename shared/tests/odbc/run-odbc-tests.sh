#!/usr/bin/env bash
# ODBC data path, documented pair: psqlODBC (open source, distribution package) -> PostgreSQL 16.
# Everything runs in Docker: a disposable postgres:16-alpine container and a test container built from the .NET SDK
# image plus unixodbc/odbc-postgresql, joined by a private network. Nothing is installed on the host.
# Usage: shared/tests/odbc/run-odbc-tests.sh [output-dir]   (default: TestResults/odbc, git-ignored)
set -euo pipefail
export MSYS_NO_PATHCONV=1
here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../../.." && pwd)"
out="${1:-$root/TestResults/odbc}"
mkdir -p "$out"
if command -v cygpath >/dev/null; then root_m="$(cygpath -m "$root")"; out_m="$(cygpath -m "$out")"; here_m="$(cygpath -m "$here")"; else root_m="$root"; out_m="$out"; here_m="$here"; fi

net=mdms-odbc-net
pg=mdms-odbc-pg
image=mdms-odbc-tests:local
secret() { printf 'Aa1x%s' "$(openssl rand -hex 16)"; }
pg_password="$(secret)"

cleanup() { docker rm -f "$pg" >/dev/null 2>&1 || true; docker network rm "$net" >/dev/null 2>&1 || true; }
trap cleanup EXIT
cleanup
docker network create "$net" >/dev/null
docker run -d --name "$pg" --network "$net" -e POSTGRES_PASSWORD="$pg_password" -e POSTGRES_DB=mdms postgres:16-alpine >/dev/null
for _ in $(seq 1 60); do
  docker exec "$pg" pg_isready -U postgres -d mdms >/dev/null 2>&1 && break
  sleep 1
done
docker exec "$pg" psql -U postgres -d mdms -Atc "SELECT version()" | tee "$out/postgres-version.txt"

docker build -q -t "$image" "$here_m" >/dev/null
docker image inspect "$image" --format 'test image {{.Id}}' | tee "$out/image.txt"

set +e
docker run --rm --network "$net" \
  -v "$root_m:/src:ro" -v "$out_m:/out" -v mdms-odbc-nuget:/root/.nuget/packages \
  -e PG_HOST="$pg" -e PG_PASSWORD="$pg_password" \
  -e MDMS_APP_DB_PASSWORD="$(secret)" -e MDMS_HES_DB_PASSWORD="$(secret)" -e MDMS_REPORT_DB_PASSWORD="$(secret)" \
  "$image" bash /src/shared/tests/odbc/in-container.sh
code=$?
set -e
echo "ODBC test container exit code: $code (logs in $out)"
exit "$code"
