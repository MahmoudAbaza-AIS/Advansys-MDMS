#!/usr/bin/env bash
# Gate for synthetic demo seeding. Disabled unless MDMS_SEED_DEMO=true; refused in Production.
set -euo pipefail
if [ "${MDMS_ENVIRONMENT:-Development}" = "Production" ]; then
  if [ "${MDMS_SEED_DEMO:-false}" = "true" ]; then
    echo "ERROR: demo seeding is refused when MDMS_ENVIRONMENT=Production." >&2
    exit 1
  fi
  echo "Demo seeding is disabled in Production."
  exit 0
fi
if [ "${MDMS_SEED_DEMO:-false}" != "true" ]; then
  echo "Demo seeding skipped (MDMS_SEED_DEMO is not true)."
  exit 0
fi
: "${MDMS_ADMIN_PASSWORD:?MDMS_SEED_DEMO=true requires MDMS_ADMIN_PASSWORD}"
: "${MDMS_DEMO_PASSWORD:?MDMS_SEED_DEMO=true requires MDMS_DEMO_PASSWORD}"
exec /opt/mdms/seed-demo.sh "${MDMS_SEED_DAYS:-2}"
