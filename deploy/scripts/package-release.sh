#!/usr/bin/env bash
# Creates the versioned delivery archive by calling package-release.ps1 through PowerShell.
# Usage: deploy/scripts/package-release.sh [output-directory] [version]
# Requires PowerShell 7 (pwsh). The PowerShell script is the reference implementation.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
out="${1:-artifacts}"
args=(-NoProfile -File "$here/package-release.ps1" -OutputDirectory "$out")
if [ -n "${2:-}" ]; then
  args+=(-Version "$2")
fi
if command -v pwsh >/dev/null 2>&1; then
  exec pwsh "${args[@]}"
fi
if command -v powershell.exe >/dev/null 2>&1; then
  exec powershell.exe "${args[@]}"
fi
echo "PowerShell (pwsh) is required to run package-release.ps1." >&2
exit 1
