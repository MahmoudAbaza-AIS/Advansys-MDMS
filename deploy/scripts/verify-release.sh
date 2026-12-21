#!/usr/bin/env bash
# Verifies a release archive by calling verify-release.ps1 through PowerShell.
# Usage: deploy/scripts/verify-release.sh <archive.zip> [--build-and-test]
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
archive="${1:?usage: verify-release.sh <archive.zip> [--build-and-test]}"
args=(-NoProfile -File "$here/verify-release.ps1" -Archive "$archive")
if [ "${2:-}" = "--build-and-test" ]; then
  args+=(-BuildAndTest)
fi
if command -v pwsh >/dev/null 2>&1; then
  exec pwsh "${args[@]}"
fi
if command -v powershell.exe >/dev/null 2>&1; then
  exec powershell.exe "${args[@]}"
fi
echo "PowerShell (pwsh) is required to run verify-release.ps1." >&2
exit 1
