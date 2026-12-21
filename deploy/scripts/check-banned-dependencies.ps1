<#
.SYNOPSIS
  Fails if a banned dependency is referenced: MediatR, AutoMapper, EF Core, Dapper, or FluentAssertions v8.

.DESCRIPTION
  Scans project files, central package files, MSBuild props/targets, NuGet restore output (project.assets.json),
  and npm package manifests and lock files. Exit code 0 = PASS, 1 = FAIL.
#>
[CmdletBinding()]
param([string]$Root)

$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }
$Root = [IO.Path]::GetFullPath($Root)

$banned = '^(MediatR(\..*)?|AutoMapper(\..*)?|Microsoft\.EntityFrameworkCore(\..*)?|Dapper(\..*)?|mediatr|automapper|dapper)$'
$findings = New-Object System.Collections.Generic.List[string]

function Test-Banned([string]$Name, [string]$Version, [string]$Source) {
    if ($Name -match $banned) {
        $findings.Add("$Source : $Name $Version")
        return
    }
    if ($Name -ieq 'FluentAssertions' -and $Version -match '^\s*[\[\(]?\s*([0-9]+)') {
        if ([int]$Matches[1] -ge 8) { $findings.Add("$Source : $Name $Version (v8 or later is banned)") }
    }
}

$skip = '\\(node_modules|\.git|reference|artifacts|bin)\\'
$files = Get-ChildItem -Path $Root -Recurse -File -Force -ErrorAction SilentlyContinue -Include *.csproj, *.props, *.targets, *.fsproj, project.assets.json, packages.lock.json, package.json, package-lock.json |
    Where-Object { $_.FullName -notmatch $skip -and $_.FullName -notmatch '\\obj\\(?!project\.assets\.json$)' }

foreach ($file in $files) {
    $rel = $file.FullName.Substring($Root.Length).TrimStart('\', '/')
    $text = [IO.File]::ReadAllText($file.FullName)
    switch -Regex ($file.Name) {
        '\.(csproj|fsproj|props|targets)$' {
            foreach ($m in [regex]::Matches($text, '<Package(?:Reference|Version)\s+[^>]*Include\s*=\s*"([^"]+)"[^>]*?(?:Version\s*=\s*"([^"]*)")?')) {
                $version = $m.Groups[2].Value
                if (-not $version) {
                    $inner = [regex]::Match($m.Value + $text.Substring($m.Index, [Math]::Min(300, $text.Length - $m.Index)), '<Version>\s*([^<]+)</Version>')
                    if ($inner.Success) { $version = $inner.Groups[1].Value }
                }
                Test-Banned $m.Groups[1].Value $version $rel
            }
        }
        '^project\.assets\.json$' {
            $json = $text | ConvertFrom-Json
            if ($json.libraries) {
                foreach ($p in $json.libraries.PSObject.Properties) {
                    $name, $version = $p.Name -split '/', 2
                    Test-Banned $name $version $rel
                }
            }
        }
        '^packages\.lock\.json$' {
            $json = $text | ConvertFrom-Json
            foreach ($fw in $json.dependencies.PSObject.Properties) {
                foreach ($p in $fw.Value.PSObject.Properties) { Test-Banned $p.Name ([string]$p.Value.resolved) $rel }
            }
        }
        '^package\.json$' {
            $json = $text | ConvertFrom-Json
            foreach ($section in 'dependencies', 'devDependencies', 'optionalDependencies', 'peerDependencies') {
                if ($json.$section) {
                    foreach ($p in $json.$section.PSObject.Properties) { Test-Banned $p.Name ([string]$p.Value) $rel }
                }
            }
        }
        '^package-lock\.json$' {
            # package-lock.json keys the root package as "", and Windows PowerShell 5 rejects an empty property name.
            $json = ($text -replace '(?m)^(\s*)""(\s*:)', '$1"__root__"$2') | ConvertFrom-Json
            if ($json.packages) {
                foreach ($p in $json.packages.PSObject.Properties) {
                    $name = $p.Name -replace '^.*node_modules/', ''
                    if ($p.Name) { Test-Banned $name ([string]$p.Value.version) $rel }
                }
            }
        }
    }
}

Write-Host "Scanned $($files.Count) dependency files under $Root."
if ($findings.Count -gt 0) {
    $findings | Sort-Object -Unique | ForEach-Object { Write-Host "BANNED  $_" }
    Write-Host "FAIL: $($findings.Count) banned dependency reference(s)."
    exit 1
}
Write-Host 'PASS: no MediatR, AutoMapper, EF Core, Dapper or FluentAssertions v8 references.'
exit 0
