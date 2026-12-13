#!/usr/bin/env bash
# Runs inside the ODBC test image (see run-odbc-tests.sh). /src is the repository (read-only), /out collects logs.
set -euo pipefail
: "${PG_HOST:?}" "${PG_PASSWORD:?}" "${MDMS_APP_DB_PASSWORD:?}" "${MDMS_HES_DB_PASSWORD:?}" "${MDMS_REPORT_DB_PASSWORD:?}"

{
  echo "== image"; . /etc/os-release; echo "os: $PRETTY_NAME"; echo "dotnet sdk: $(dotnet --version)"
  echo "== odbcinst -q -d"; odbcinst -q -d
  echo "== odbcinst -j"; odbcinst -j
  echo "== packages"; dpkg-query -W -f='${Package} ${Version}\n' odbc-postgresql unixodbc unixodbc-common libodbc2 libodbcinst2 2>/dev/null || true
  echo "== /etc/odbcinst.ini"; cat /etc/odbcinst.ini
} | tee /out/environment.txt

# Copy only what the build needs; bin/obj from the Windows host are excluded, reference/ is never copied.
mkdir -p /work
tar -C /src -cf - --exclude=bin --exclude=obj --exclude=TestResults \
    Advansys.Mdms.slnx Directory.Build.props Directory.Packages.props global.json shared database \
  | tar -C /work -xf -
# The image's SDK may be a later feature band than global.json pins (10.0.3xx); allow it inside the container only.
sed -i 's/"latestPatch"/"latestFeature"/' /work/global.json
cd /work

echo "== dbtool init (Npgsql, setup identity) into a fresh PostgreSQL database" | tee /out/dbtool.txt
dotnet run --project database/tools/Advansys.Mdms.DbTool -- init \
  --connection "Host=$PG_HOST;Port=5432;Database=mdms;Username=postgres;Password=$PG_PASSWORD" \
  --from 2026-11-25 --to 2026-12-15 2>&1 | tee -a /out/dbtool.txt

odbc() { echo "Driver={PostgreSQL Unicode};Server=$PG_HOST;Port=5432;Database=mdms;Uid=$1;Pwd=$2;"; }
export MDMS_ODBC_APP_CONNECTION="$(odbc mdms_app "$MDMS_APP_DB_PASSWORD")"
export MDMS_ODBC_HES_CONNECTION="$(odbc mdms_hes "$MDMS_HES_DB_PASSWORD")"

set +e
MDMS_ODBC_REPORT=/out/driver.txt dotnet test --project shared/tests/Advansys.Data.Odbc.Tests 2>&1 | tee /out/odbc-tests.txt
code=${PIPESTATUS[0]}
echo "dotnet test exit code: $code" | tee -a /out/odbc-tests.txt
exit "$code"
