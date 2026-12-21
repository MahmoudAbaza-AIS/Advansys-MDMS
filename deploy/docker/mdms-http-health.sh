#!/bin/bash
# HTTP health probe for .NET runtime images, which do not include curl or wget.
# Bash is required because /dev/tcp is a Bash feature; Debian's /bin/sh (dash) does not support it.
# Usage: mdms-http-health http://127.0.0.1:8080/health/ready
# Exit 0 when the response status is 200.
set -eu
url="${1:?url required}"
rest="${url#http://}"
hostport="${rest%%/*}"
path="/${rest#*/}"
host="${hostport%%:*}"
port="${hostport##*:}"
[ "$port" = "$host" ] && port=80

exec 3<>"/dev/tcp/${host}/${port}"
printf 'GET %s HTTP/1.1\r\nHost: %s\r\nConnection: close\r\n\r\n' "$path" "$host" >&3
IFS= read -r status <&3 || true
exec 3<&-
case "$status" in
  *" 200 "*) exit 0 ;;
  *) echo "unhealthy: ${status:-no response}" >&2; exit 1 ;;
esac
