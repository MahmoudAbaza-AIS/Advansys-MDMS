<#
.SYNOPSIS
  Lists licences of restored NuGet packages and installed npm packages, and fails on missing or disallowed licences.

.DESCRIPTION
  NuGet licences are read from the .nuspec files in the local NuGet package cache for every package listed in
  project.assets.json of restored projects. npm licences are read from package.json of installed packages.
  Output: <OutputDirectory>/licenses-nuget.csv, licenses-npm.csv and licenses-summary.md.
  Disallowed: AGPL, SSPL, and packages without licence information, unless listed in -Allow.
  Exit code 0 = PASS, 1 = FAIL.
#>
[CmdletBinding()]
param(
    [string]$Root,
    [string]$OutputDirectory,
    [string[]]$Allow = @()
)

$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }
$Root = (Resolve-Path $Root).Path
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $Root 'artifacts\licenses' }
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null

$nugetRoot = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path ([Environment]::GetFolderPath('UserProfile')) '.nuget\packages' }
$disallowed = '(?i)\b(AGPL|SSPL)'

$nuget = @{}
$assets = Get-ChildItem -Path $Root -Recurse -Filter project.assets.json -File |
    Where-Object { $_.FullName -notmatch '[\\/](node_modules|\.git|reference|artifacts)[\\/]' }
foreach ($a in $assets) {
    $json = Get-Content $a.FullName -Raw | ConvertFrom-Json
    foreach ($lib in $json.libraries.PSObject.Properties) {
        if ($lib.Value.type -ne 'package') { continue }
        $name, $version = $lib.Name -split '/', 2
        $key = "$name/$version"
        if ($nuget.ContainsKey($key)) { continue }
        $dir = Join-Path $nugetRoot (Join-Path $name.ToLowerInvariant() $version)
        $nuspec = Get-ChildItem -Path $dir -Filter *.nuspec -File -ErrorAction SilentlyContinue | Select-Object -First 1
        $license = 'UNKNOWN'
        if ($nuspec) {
            [xml]$x = Get-Content $nuspec.FullName -Raw
            $node = $x.package.metadata.license
            if ($node) {
                if ($node.type -eq 'expression') { $license = [string]$node.'#text' }
                elseif ($node.type -eq 'file') { $license = "file: $($node.'#text')" }
            }
            elseif ($x.package.metadata.licenseUrl) { $license = "url: $($x.package.metadata.licenseUrl)" }
        }
        $nuget[$key] = [pscustomobject]@{ Package = $name; Version = $version; License = $license }
    }
}

$npm = @{}
foreach ($dir in @('frontend', 'hes-simulator\control-ui')) {
    $modules = Join-Path $Root (Join-Path $dir 'node_modules')
    if (-not (Test-Path $modules)) { continue }
    $pkgFiles = Get-ChildItem -Path $modules -Recurse -Filter package.json -File -Depth 3 |
        Where-Object { $_.Directory.Parent.Name -eq 'node_modules' -or $_.Directory.Parent.Parent.Name -eq 'node_modules' }
    foreach ($p in $pkgFiles) {
        try { $meta = Get-Content $p.FullName -Raw | ConvertFrom-Json } catch { continue }
        if (-not $meta.name -or -not $meta.version) { continue }
        $license = 'UNKNOWN'
        if ($meta.license -is [string]) { $license = $meta.license }
        elseif ($meta.license.type) { $license = $meta.license.type }
        elseif ($meta.licenses) { $license = (@($meta.licenses | ForEach-Object { if ($_.type) { $_.type } else { $_ } }) -join ' OR ') }
        $key = "$($meta.name)/$($meta.version)"
        if (-not $npm.ContainsKey($key)) {
            $npm[$key] = [pscustomobject]@{ Package = $meta.name; Version = $meta.version; License = $license; Source = $dir.Replace('\', '/') }
        }
    }
}

$nugetRows = @($nuget.Values | Sort-Object Package, Version)
$npmRows = @($npm.Values | Sort-Object Package, Version)
$nugetRows | Export-Csv -Path (Join-Path $OutputDirectory 'licenses-nuget.csv') -NoTypeInformation -Encoding UTF8
$npmRows | Export-Csv -Path (Join-Path $OutputDirectory 'licenses-npm.csv') -NoTypeInformation -Encoding UTF8

$problems = @()
$ownerDecisions = @()
# Licences that are not SPDX expressions (a licence file or URL) must be reviewed in license-review.json, so a
# proprietary licence cannot pass unnoticed (Phase F, WP-05: Microsoft.Data.SqlClient.SNI.runtime had passed this way).
$reviewPath = Join-Path $PSScriptRoot 'license-review.json'
$review = if (Test-Path $reviewPath) { (Get-Content $reviewPath -Raw -Encoding UTF8 | ConvertFrom-Json).packages } else { $null }
foreach ($r in $nugetRows + $npmRows) {
    if ($Allow -contains $r.Package) { continue }
    if ($r.License -eq 'UNKNOWN') { $problems += "$($r.Package) $($r.Version): licence information missing" }
    elseif ($r.License -match $disallowed) { $problems += "$($r.Package) $($r.Version): disallowed licence $($r.License)" }
    elseif ($r.License -match '^(file|url):') {
        $entry = if ($review) { $review.PSObject.Properties[$r.Package].Value } else { $null }
        if (-not $entry -or @($entry.versions) -notcontains $r.Version) {
            $problems += "$($r.Package) $($r.Version): licence '$($r.License)' is not an SPDX expression and is not reviewed in .github/scripts/license-review.json"
        }
        elseif (-not $entry.openSource) {
            $ownerDecisions += "$($r.Package) $($r.Version): $($entry.licenseName) - $($entry.status)"
        }
    }
}

$summary = New-Object System.Collections.Generic.List[string]
$summary.Add('# Licence report')
$summary.Add('')
$summary.Add("NuGet packages: $($nugetRows.Count). npm packages: $($npmRows.Count).")
$summary.Add('')
$summary.Add('| Ecosystem | Licence | Packages |')
$summary.Add('|---|---|---|')
foreach ($g in ($nugetRows | Group-Object License | Sort-Object Name)) { $summary.Add("| NuGet | $($g.Name) | $($g.Count) |") }
foreach ($g in ($npmRows | Group-Object License | Sort-Object Name)) { $summary.Add("| npm | $($g.Name) | $($g.Count) |") }
$summary.Add('')
if ($problems.Count) {
    $summary.Add('## Findings')
    $problems | ForEach-Object { $summary.Add("- $_") }
}
else {
    $summary.Add('No missing, disallowed or unreviewed licences.')
}
if ($ownerDecisions.Count) {
    $summary.Add('')
    $summary.Add('## Not open source: owner decision pending (decision 4)')
    $ownerDecisions | ForEach-Object { $summary.Add("- $_") }
}
[IO.File]::WriteAllLines((Join-Path $OutputDirectory 'licenses-summary.md'), $summary)

$summary | ForEach-Object { Write-Host $_ }
if ($assets.Count -eq 0) {
    Write-Host 'FAIL: no project.assets.json found. Run dotnet restore first.'
    exit 1
}
if ($problems.Count) {
    Write-Host "FAIL: $($problems.Count) licence finding(s)."
    exit 1
}
if ($ownerDecisions.Count) {
    Write-Host "PASS: licence check, with $($ownerDecisions.Count) reviewed package(s) that are not open source (owner decision pending, decision 4)."
}
else {
    Write-Host 'PASS: licence check.'
}
exit 0
