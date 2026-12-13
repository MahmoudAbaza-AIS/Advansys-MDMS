#!/usr/bin/env bash
# Initialise and verify the local PostgreSQL started by deploy/docker-compose.yml.
# Usage: database/scripts/init-local-postgres.sh [database-name]
#   Reads deploy/.env (create it with: python deploy/scripts/new-local-env.py).
#   The target database must be empty; the installer refuses an existing installation.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
ENV_FILE="$ROOT/deploy/.env"
[ -f "$ENV_FILE" ] || { echo "Missing $ENV_FILE (run: python deploy/scripts/new-local-env.py)"; exit 1; }
set -a; . "$ENV_FILE"; set +a
DB="${1:-$MDMS_DB_NAME}"
CS="Host=localhost;Port=${MDMS_DB_PORT};Database=${DB};Username=${MDMS_DB_SETUP_USER};Password=${MDMS_DB_SETUP_PASSWORD}"
TOOL=(dotnet run --project "$ROOT/database/tools/Advansys.Mdms.DbTool" --)
"${TOOL[@]}" check --root "$ROOT"
"${TOOL[@]}" init --root "$ROOT" --connection "$CS"
"${TOOL[@]}" verify --root "$ROOT" --connection "$CS"
