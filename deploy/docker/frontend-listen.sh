#!/bin/sh
# nginx entrypoint hook, run after the configuration template has been substituted.
# The server listens on 8080 and on the published web port, so the API can reach the OIDC issuer URL
# inside Compose. nginx refuses a configuration that declares the same address and port twice, so when the
# published web port is 8080 the repeated "listen 8080;" line is removed.
set -eu

conf=/etc/nginx/conf.d/default.conf
port="${MDMS_WEB_PORT:-8088}"

case "$port" in
    ''|*[!0-9]*)
        echo "MDMS_WEB_PORT must be a port number; got '$port'." >&2
        exit 1
        ;;
esac

if [ "$port" = "8080" ]; then
    awk '
        /^[[:space:]]*listen 8080;[[:space:]]*$/ { seen++; if (seen > 1) next }
        { print }
    ' "$conf" > "$conf.tmp"
    cat "$conf.tmp" > "$conf"
    rm -f "$conf.tmp"
fi
