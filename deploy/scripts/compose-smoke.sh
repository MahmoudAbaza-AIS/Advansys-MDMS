#!/usr/bin/env bash
# Clean-state Docker Compose smoke test (decision 27, Phase F WP-11).
# Builds every image from its Dockerfile, starts the stack with the demo profile, waits for the demo seed, checks
# every health endpoint and the seeded rows, then removes the project with `down -v` (its own containers, network
# and volume only).
#
# Usage: deploy/scripts/compose-smoke.sh <env-file> [project-name] [extra compose file ...]
#   CI:    deploy/scripts/compose-smoke.sh deploy/.env   (with MDMS_SEED_DEMO=true and MDMS_BOOTSTRAP_ADMIN=true)
#   Local: deploy/scripts/compose-smoke.sh /tmp/phasef.env mdms-phasef /tmp/phasef-override.yml
#          (an override that moves ports, so it can run beside another stack)
# Environment: KEEP_STACK=1 skips the final `down -v` (for inspection). NO_BUILD=1 uses images that already exist
#   (for example from deploy/scripts/build-images-offline.ps1 where registry access is blocked) and never pulls.
#   The container names are prefixed with the project name (MDMS_CONTAINER_PREFIX), so the smoke test never
#   clashes with the readable names of a running local stack (MDMS-API, MDMS-Web-App, ...).
set -uo pipefail

env_file="$1"; project="${2:-mdms-smoke}"; shift; [ $# -gt 0 ] && shift
export MDMS_CONTAINER_PREFIX="$project"
root="$(cd "$(dirname "$0")/../.." && pwd)"
files=(-f "$root/deploy/docker-compose.yml")
for extra in "$@"; do files+=(-f "$extra"); done
dc() { docker compose -p "$project" "${files[@]}" --env-file "$env_file" --profile demo "$@"; }
port() { grep -E "^$1=" "$env_file" | tail -1 | cut -d= -f2; }

cleanup() {
  status=$?
  if [ "$status" -ne 0 ]; then
    echo "== FAILED (exit $status): service states and last log lines"
    dc ps -a || true
    dc logs --no-color --tail 60 || true
  fi
  if [ "${KEEP_STACK:-0}" != "1" ]; then
    echo "== docker compose down -v (project $project)"
    dc down -v --remove-orphans || true
  fi
  exit "$status"
}
trap cleanup EXIT

start=$(date +%s)
echo "== build images from the Dockerfiles"
if [ "${NO_BUILD:-0}" = "1" ]; then
  echo "NO_BUILD=1: using existing images, no build, no pull"
else
  dc build --pull || exit 10
fi

echo "== start (demo profile)"
if [ "${NO_BUILD:-0}" = "1" ]; then dc up -d --no-build --pull never || exit 11; else dc up -d || exit 11; fi

echo "== wait for the demo seed to finish"
seed_rc=$(dc wait demo-seed 2>/dev/null | tail -1)
echo "demo-seed exit code: ${seed_rc:-unknown}"
[ "${seed_rc:-1}" = "0" ] || exit 12

echo "== health checks"
api=$(port MDMS_API_PORT); api=${api:-5237}
worker=$(port MDMS_WORKER_PORT); worker=${worker:-5238}
sim=$(port MDMS_SIM_PORT); sim=${sim:-5080}
billing=$(port MDMS_BILLING_PORT); billing=${billing:-5183}
web=$(port MDMS_WEB_PORT); web=${web:-8088}
fail=0
for url in "http://127.0.0.1:$api/health/ready" "http://127.0.0.1:$worker/health/ready" "http://127.0.0.1:$sim/health/ready" \
           "http://127.0.0.1:$billing/health/live" "http://127.0.0.1:$web/healthz" "http://127.0.0.1:$web/api/v1/auth/config"; do
  code=$(curl -s -o /dev/null -w '%{http_code}' --max-time 10 "$url")
  echo "$code $url"
  [ "$code" = "200" ] || fail=1
done
unhealthy=$(dc ps --format '{{.Service}} {{.Health}}' | awk '$2 != "" && $2 != "healthy" {print}')
[ -z "$unhealthy" ] || { echo "not healthy: $unhealthy"; fail=1; }
[ "$fail" = "0" ] || exit 13

echo "== seeded data"
db_user=$(port MDMS_DB_SETUP_USER); db_user=${db_user:-mdms_setup}
db_name=$(port MDMS_DB_NAME); db_name=${db_name:-mdms}
counts=$(dc exec -T db psql -U "$db_user" -d "$db_name" -tA -F ' ' -c \
  "SELECT (SELECT count(*) FROM mdm.device), (SELECT count(*) FROM mdm.service_point), (SELECT count(*) FROM mdm.interval_value), (SELECT count(*) FROM mdm.usage_txn)")
echo "devices service_points interval_values usage_transactions: $counts"
read -r devices sps intervals usage <<<"$counts"
[ "${devices:-0}" -ge 2000 ] && [ "${sps:-0}" -ge 2000 ] && [ "${intervals:-0}" -gt 0 ] || exit 14

echo "== PASS in $(( $(date +%s) - start )) s"
