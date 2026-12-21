#!/bin/sh
# Creates or resets the local administrator through `Advansys.Mdms.Api create-admin`.
# Runs only when MDMS_BOOTSTRAP_ADMIN=true. The password comes from MDMS_ADMIN_PASSWORD and is never printed.
set -eu
if [ "${MDMS_BOOTSTRAP_ADMIN:-false}" != "true" ]; then
  echo "Administrator bootstrap skipped (MDMS_BOOTSTRAP_ADMIN is not true)."
  exit 0
fi
if [ -z "${MDMS_ADMIN_PASSWORD:-}" ]; then
  echo "ERROR: MDMS_BOOTSTRAP_ADMIN=true requires MDMS_ADMIN_PASSWORD." >&2
  exit 1
fi
cd /app
exec dotnet Advansys.Mdms.Api.dll create-admin "${MDMS_ADMIN_USER:-admin}"
