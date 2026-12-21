<#
.SYNOPSIS
  Fails when a banned dependency is referenced: MediatR, AutoMapper, EF Core, Dapper, FluentAssertions v8.

.DESCRIPTION
  Inspects package declarations only:
    - Include / Update / Version attributes of PackageReference and PackageVersion in project and MSBuild files
    - package entries in NuGet restore output (project.assets.json) and packages.lock.json
    - dependency entries in npm package.json and package-lock.json
  Comments and documentation text are ignored. FluentAssertions is banned from version 8 onwards;
  its version is read from the declaration or from Directory.Packages.props under central package management.
  Exit code 0 = PASS, 1 = FAIL.
#>
[CmdletBinding()]
param([string]$Root)

$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }
$Root = (Resolve-Path $Root).Path

$excluded = '[\\/](bin|node_modules|\.git|reference|artifacts|TestResults)[\\/]'
$files = @(Get-ChildItem -Path $Root -Recurse -File -Force -ErrorAction SilentlyContinue |
    Where-Object {
        $_.FullName -notmatch $excluded -and (
            ($_.FullName -notmatch '[\\/]obj[\\/]' -and $_.Name -match '\.(csproj|fsproj|vbproj|props|targets)$') -or
            $_.Name -in @('project.assets.json', 'packages.lock.json', 'package.json', 'package-lock.json', 'packages.config')
        )
    })

$findings = New-Object System.Collections.Generic.List[string]
function Add-Finding([string]$File, [string]$Message) {
    $rel = $File.Substring($Root.Length).TrimStart('\', '/').Replace('\', '/')
    $findings.Add("${rel}: $Message")
}

function Test-BannedName([string]$Name) {
    if ($Name -match '^(?i)(MediatR|AutoMapper|Dapper)(\..+)?$') { return $true }
    if ($Name -match '^(?i)(Microsoft\.)?EntityFrameworkCore(\..+)?$') { return $true }
    if ($Name -match '^(?i)Microsoft\.EntityFrameworkCore(\..+)?$') { return $true }
    return $false
}

$central = @{}
$centralFile = Join-Path $Root 'Directory.Packages.props'
if (Test-Path $centralFile) {
    [xml]$cx = Get-Content $centralFile -Raw
    foreach ($n in $cx.SelectNodes('//PackageVersion')) { $central[$n.Include] = [string]$n.Version }
}

foreach ($file in $files) {
    $text = [IO.File]::ReadAllText($file.FullName)
    switch -Regex ($file.Name) {
        '\.(csproj|fsproj|vbproj|props|targets)$|^packages\.config$' {
            $text = [regex]::Replace($text, '(?s)<!--.*?-->', '')
            try { [xml]$xml = $text } catch { Add-Finding $file.FullName 'could not parse XML'; continue }
            foreach ($n in $xml.SelectNodes('//PackageReference | //PackageVersion | //package')) {
                $id = if ($n.Include) { $n.Include } elseif ($n.Update) { $n.Update } elseif ($n.id) { $n.id } else { '' }
                if (-not $id) { continue }
                if (Test-BannedName $id) { Add-Finding $file.FullName "banned package $id" }
                if ($id -match '^(?i)FluentAssertions(\..+)?$') {
                    $version = if ($n.Version) { [string]$n.Version } elseif ($n.version) { [string]$n.version } elseif ($central.ContainsKey($id)) { $central[$id] } else { '' }
                    $child = $n.SelectSingleNode('Version')
                    if (-not $version -and $child) { $version = $child.InnerText }
                    if ($version -match '^\D*(\d+)' -and [int]$Matches[1] -ge 8) { Add-Finding $file.FullName "banned package $id $version" }
                    elseif (-not $version) { Add-Finding $file.FullName "FluentAssertions referenced without a resolvable version" }
                }
            }
        }
        '^project\.assets\.json$' {
            $json = $text | ConvertFrom-Json
            foreach ($lib in $json.libraries.PSObject.Properties) {
                $name, $version = $lib.Name -split '/', 2
                if (Test-BannedName $name) { Add-Finding $file.FullName "banned package $name $version" }
                if ($name -match '^(?i)FluentAssertions' -and $version -match '^(\d+)' -and [int]$Matches[1] -ge 8) { Add-Finding $file.FullName "banned package $name $version" }
            }
        }
        '^packages\.lock\.json$' {
            $json = $text | ConvertFrom-Json
            foreach ($fw in $json.dependencies.PSObject.Properties) {
                foreach ($dep in $fw.Value.PSObject.Properties) {
                    if (Test-BannedName $dep.Name) { Add-Finding $file.FullName "banned package $($dep.Name)" }
                    $resolved = [string]$dep.Value.resolved
                    if ($dep.Name -match '^(?i)FluentAssertions' -and $resolved -match '^(\d+)' -and [int]$Matches[1] -ge 8) { Add-Finding $file.FullName "banned package $($dep.Name) $resolved" }
                }
            }
        }
        '^package(-lock)?\.json$' {
            # package-lock.json keys the root package as "", and Windows PowerShell 5 rejects an empty property name.
            $json = ($text -replace '(?m)^(\s*)""(\s*:)', '$1"__root__"$2') | ConvertFrom-Json
            $names = @()
            foreach ($section in @('dependencies', 'devDependencies', 'optionalDependencies', 'peerDependencies')) {
                if ($json.$section) { $names += @($json.$section.PSObject.Properties | ForEach-Object { $_.Name }) }
            }
            if ($json.packages) {
                # The root entry of package-lock.json has an empty key, which Windows PowerShell 5 cannot read through .Name on the collection.
                $names += @($json.packages.PSObject.Properties | ForEach-Object { ($_.Name -split 'node_modules/')[-1] })
            }
            foreach ($name in $names | Where-Object { $_ }) {
                if (Test-BannedName $name) { Add-Finding $file.FullName "banned package $name" }
            }
        }
    }
}

$findings = @($findings | Sort-Object -Unique)
Write-Host "Scanned $($files.Count) dependency files."
if ($findings.Count -gt 0) {
    $findings | ForEach-Object { Write-Host "FAIL  $_" }
    Write-Host "FAIL: $($findings.Count) banned dependency reference(s)."
    exit 1
}
Write-Host 'PASS: no MediatR, AutoMapper, EF Core, Dapper or FluentAssertions v8 references.'
exit 0
