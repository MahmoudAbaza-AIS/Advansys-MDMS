#!/usr/bin/env bash
# Runs one test project and fails when tests are skipped unexpectedly or too few tests ran, so a skipped or
# empty suite cannot pass silently (Phase F, WP-03).
#
# Usage: run-dotnet-tests.sh <project-dir> <expected-skips> <minimum-total> [extra dotnet test arguments...]
#   expected-skips  exact number of skipped tests this job is allowed (each skip must carry a reason in the test)
#   minimum-total   fewest tests that must be discovered; protects against filters or fixtures that select nothing
set -uo pipefail

project="$1"; expected_skips="$2"; minimum_total="$3"; shift 3
log="$(mktemp)"

start=$(date +%s)
dotnet test --project "$project" -c Release --output Detailed "$@" 2>&1 | tee "$log"
rc=${PIPESTATUS[0]}
secs=$(( $(date +%s) - start ))

# Microsoft.Testing.Platform summary lines: "  total: 26", "  skipped: 3", ... (one block per test assembly).
sum() { grep -E "^\s+$1: [0-9]+$" "$log" | awk '{s += $2} END {print s + 0}'; }
total=$(sum total); skipped=$(sum skipped); failed=$(sum failed); succeeded=$(sum succeeded)

echo "::group::Test summary for $project"
echo "total=$total succeeded=$succeeded failed=$failed skipped=$skipped expected_skips=$expected_skips minimum_total=$minimum_total seconds=$secs exit=$rc"
grep -E "^skipped " "$log" || true
echo "::endgroup::"

status=0
if [ "$rc" -ne 0 ]; then echo "FAIL: dotnet test exit code $rc"; status=1; fi
if [ "$total" -lt "$minimum_total" ]; then echo "FAIL: $total tests ran, at least $minimum_total expected"; status=1; fi
if [ "$skipped" -ne "$expected_skips" ]; then echo "FAIL: $skipped tests skipped, exactly $expected_skips expected"; status=1; fi
rm -f "$log"
[ "$status" -eq 0 ] && echo "PASS: $succeeded passed, $skipped skipped as expected, in ${secs}s"
exit "$status"
