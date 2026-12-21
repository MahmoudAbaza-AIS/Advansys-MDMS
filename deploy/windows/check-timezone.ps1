<#
.SYNOPSIS
  Checks that the host time-zone data knows Africa/Cairo, including Egypt's daylight-saving rules from 2023 (Q-10).

.DESCRIPTION
  Local business days are computed from the configured zone (default Africa/Cairo). The check loads the zone
  through .NET and verifies the length of the 2026 daylight-saving transition days:
    2026-04-24 has 23 hours, 2026-10-29 has 25 hours.
  Exit code 0 = PASS, 1 = FAIL.
#>
[CmdletBinding()]
param([string]$TimeZoneId = 'Africa/Cairo')

$ErrorActionPreference = 'Stop'
$zone = $null
$resolved = $TimeZoneId
try {
    $zone = [TimeZoneInfo]::FindSystemTimeZoneById($TimeZoneId)
}
catch {
    $windowsId = $null
    if ([TimeZoneInfo].GetMethod('TryConvertIanaIdToWindowsId')) {
        if ([TimeZoneInfo]::TryConvertIanaIdToWindowsId($TimeZoneId, [ref]$windowsId)) {
            $resolved = $windowsId
            $zone = [TimeZoneInfo]::FindSystemTimeZoneById($windowsId)
        }
    }
    if (-not $zone -and $TimeZoneId -eq 'Africa/Cairo') {
        $resolved = 'Egypt Standard Time'
        try { $zone = [TimeZoneInfo]::FindSystemTimeZoneById($resolved) } catch { $zone = $null }
    }
}

if (-not $zone) {
    Write-Host "FAIL: time zone '$TimeZoneId' was not found on this host."
    exit 1
}

function Get-DayStartUtc([DateTime]$LocalMidnight) {
    if ($zone.IsInvalidTime($LocalMidnight)) {
        $offset = $zone.GetUtcOffset($LocalMidnight.AddHours(-3))
    }
    elseif ($zone.IsAmbiguousTime($LocalMidnight)) {
        $offset = ($zone.GetAmbiguousTimeOffsets($LocalMidnight) | Measure-Object -Maximum).Maximum
    }
    else {
        $offset = $zone.GetUtcOffset($LocalMidnight)
    }
    return $LocalMidnight - $offset
}

$failed = $false
Write-Host "Time zone '$TimeZoneId' resolved as '$($zone.Id)' ($resolved)."
foreach ($case in @(@('2026-04-24', 23), @('2026-10-29', 25), @('2026-06-15', 24))) {
    $day = [DateTime]::ParseExact($case[0], 'yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture)
    $hours = ((Get-DayStartUtc $day.AddDays(1)) - (Get-DayStartUtc $day)).TotalHours
    $ok = [int]$hours -eq $case[1]
    if (-not $ok) { $failed = $true }
    Write-Host ("{0}  {1}: {2} hours (expected {3})" -f $(if ($ok) { 'PASS' } else { 'FAIL' }), $case[0], $hours, $case[1])
}

if ($failed) {
    Write-Host 'FAIL: time-zone data does not contain the expected Egypt daylight-saving transitions. Install current OS time-zone updates.'
    exit 1
}
Write-Host 'PASS: time-zone data for Africa/Cairo matches the expected 2026 transitions.'
exit 0
