#!/usr/bin/env bash
# Seeds a DEMO/TEST MDMS with synthetic data. Never run against production: it creates demo users and fake meters.
#   1. reference data: districts D01..D10, tariffs E-RES/E-COM/W-RES/W-COM (placeholders, not utility tariffs)
#   2. demo users ops, ops2, dqa, bil, int, aud (password from MDMS_DEMO_PASSWORD) with the PROPOSED roles
#   3. imports the simulator fleet (default 2,000 meters: 1,400 electricity + 600 water) through the MDMS import API
#   4. back-fills N days of readings through the simulator (default 14) and waits for the worker to drain the backlog
#
# Usage: MDMS_ADMIN_PASSWORD=... MDMS_DEMO_PASSWORD=... deploy/scripts/seed-demo.sh [days]
# Env:   MDMS_API_URL (default http://127.0.0.1:5237)  MDMS_SIM_URL (default http://127.0.0.1:5080)
#        PYTHON (interpreter, default python3)  MDMS_ADMIN_USER (default admin)  MDMS_SIM_API_KEY (optional)  MDMS_SEED_METERS (default: whole fleet)
set -euo pipefail
api="${MDMS_API_URL:-http://127.0.0.1:5237}"
sim="${MDMS_SIM_URL:-http://127.0.0.1:5080}"
days="${1:-14}"
admin="${MDMS_ADMIN_USER:-admin}"
: "${MDMS_ADMIN_PASSWORD:?set MDMS_ADMIN_PASSWORD}"
: "${MDMS_DEMO_PASSWORD:?set MDMS_DEMO_PASSWORD (demo users)}"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
simkey=()
[ -n "${MDMS_SIM_API_KEY:-}" ] && simkey=(-H "X-Api-Key: $MDMS_SIM_API_KEY")

json() { "${PYTHON:-python3}" -c 'import json,sys; d=json.load(sys.stdin); print(eval(sys.argv[1], {"d": d}))' "$1"; }

token=$(curl -sf -X POST "$api/api/v1/auth/login" -H 'Content-Type: application/json' \
  -d "{\"username\":\"$admin\",\"password\":\"$MDMS_ADMIN_PASSWORD\"}" | json 'd["accessToken"]')
auth=(-H "Authorization: Bearer $token")
put() { curl -sf -X PUT "$api$1" "${auth[@]}" -H 'Content-Type: application/json' -d "$2" >/dev/null; }
post() { curl -sf -X POST "$api$1" "${auth[@]}" -H 'Content-Type: application/json' -d "$2"; }

echo "== reference data"
for i in $(seq -w 1 10); do put /api/v1/districts "{\"code\":\"D$i\",\"name\":\"Demo district $i\",\"governorate\":\"Cairo\"}"; done
put /api/v1/tariffs '{"code":"E-RES","name":"Electricity residential (demo)","serviceType":"E"}'
put /api/v1/tariffs '{"code":"E-COM","name":"Electricity commercial (demo)","serviceType":"E"}'
put /api/v1/tariffs '{"code":"W-RES","name":"Water residential (demo)","serviceType":"W"}'
put /api/v1/tariffs '{"code":"W-COM","name":"Water commercial (demo)","serviceType":"W"}'

echo "== demo users"
for pair in ops:OPS ops2:OPS dqa:DQA bil:BIL int:INT aud:AUD; do
  u="${pair%%:*}"; r="${pair##*:}"
  post /api/v1/admin/users "{\"username\":\"$u\",\"displayName\":\"Demo $r ($u)\",\"authSource\":\"LOCAL\",\"isActive\":true,\"roles\":[\"$r\"],\"password\":\"$MDMS_DEMO_PASSWORD\"}" >/dev/null 2>&1 \
    || echo "   $u exists (unchanged)"
done

echo "== fleet master data from the simulator"
curl -sf "${simkey[@]}" -o "$work/md.zip" "$sim/api/v1/sim/masterdata"
(cd "$work" && unzip -oq md.zip)
for pair in accounts.csv:ACCOUNT service_points.csv:SERVICE_POINT devices.csv:DEVICE installs.csv:INSTALL; do
  f="${pair%%:*}"; t="${pair##*:}"
  r=$(curl -sf -X POST "$api/api/v1/imports" "${auth[@]}" -F "file=@$work/$f" -F "importType=$t")
  echo "   $t: $(echo "$r" | json 'd["job"]["status"] + " total=" + str(d["job"]["totalRows"]) + " created=" + str(d["job"]["createdRows"]) + " unchanged=" + str(d["job"]["unchangedRows"]) + " failed=" + str(d["job"]["failedRows"])')"
done

echo "== back-fill $days day(s) through the simulator"
to=$(date -u -d 'yesterday' +%F 2>/dev/null || "${PYTHON:-python3}" -c 'import datetime;print(datetime.date.today()-datetime.timedelta(days=1))')
from=$(date -u -d "$to -$((days - 1)) days" +%F 2>/dev/null || "${PYTHON:-python3}" -c "import datetime;print(datetime.date.fromisoformat('$to')-datetime.timedelta(days=$((days - 1))))")
meters=${MDMS_SEED_METERS:+,\"meters\":$MDMS_SEED_METERS}
curl -sf -X POST "$sim/api/v1/sim/backfill" "${simkey[@]}" -H 'Content-Type: application/json' -d "{\"from\":\"$from\",\"to\":\"$to\"$meters,\"defectPercent\":5}" >/dev/null
echo "   requested $from .. $to"

echo "== waiting for the worker to drain the landing backlog"
for _ in $(seq 1 720); do
  left=$(curl -sf "$api/api/v1/ingestion/backlog" "${auth[@]}" | json 'sum(x["count"] for x in d["landing"] if x["status"] in ("NEW","PICKED"))')
  echo "   landing NEW/PICKED: $left"
  [ "$left" = 0 ] && break
  sleep 10
done
echo "Done. Sign in at the web application with '$admin' or a demo user."
