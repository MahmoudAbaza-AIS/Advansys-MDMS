#!/bin/bash
# Local OIDC testing: assigns MDMS_KEYCLOAK_DEMO_PASSWORD to the imported realm users.
# The realm file contains no passwords. Skips when the variable is empty.
set -euo pipefail
if [ -z "${MDMS_KEYCLOAK_DEMO_PASSWORD:-}" ]; then
  echo "MDMS_KEYCLOAK_DEMO_PASSWORD is empty; realm user passwords were not set."
  exit 0
fi
kc=/opt/keycloak/bin/kcadm.sh
"$kc" config credentials --server http://keycloak:8080 --realm master \
  --user "${KC_BOOTSTRAP_ADMIN_USERNAME:-admin}" --password "${KC_BOOTSTRAP_ADMIN_PASSWORD:?set MDMS_KEYCLOAK_ADMIN_PASSWORD}" >/dev/null
for user in admin ops; do
  "$kc" set-password -r mdms --username "$user" --new-password "$MDMS_KEYCLOAK_DEMO_PASSWORD" >/dev/null
  echo "Password set for Keycloak user '$user' in realm mdms."
done
