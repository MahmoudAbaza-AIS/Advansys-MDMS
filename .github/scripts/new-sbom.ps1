<#
.SYNOPSIS
  Generates CycloneDX software bills of materials for the .NET solution and the npm projects.

.DESCRIPTION
  Uses the CycloneDX .NET tool (pinned version) for Advansys.Mdms.slnx and `npm sbom` for frontend and
  hes-simulator/control-ui. Output goes to <OutputDirectory>.
#>
[CmdletBinding()]
param(
    [string]$Root,
    [string]$OutputDirectory,
    [string]$CycloneDxVersion = '6.3.2'
)

$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }
$Root = (Resolve-Path $Root).Path
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $Root 'artifacts\sbom' }
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$tools = Join-Path $Root 'artifacts\tools'
New-Item -ItemType Directory -Force -Path $tools | Out-Null

$tool = Join-Path $tools $(if ($IsWindows -or $env:OS -eq 'Windows_NT') { 'dotnet-CycloneDX.exe' } else { 'dotnet-CycloneDX' })
if (-not (Test-Path $tool)) {
    & dotnet tool install CycloneDX --version $CycloneDxVersion --tool-path $tools
    if ($LASTEXITCODE -ne 0) { throw "Installing CycloneDX $CycloneDxVersion failed." }
}

& $tool (Join-Path $Root 'Advansys.Mdms.slnx') -o $OutputDirectory -F Json -fn 'sbom-dotnet.cdx.json' -t
if ($LASTEXITCODE -ne 0) { throw 'CycloneDX generation for .NET failed.' }

# Components whose nuspec has a licence file instead of an SPDX expression come out of CycloneDX without a licence.
# Copy the reviewed licence name from license-review.json so the SBOM states it (Phase F, WP-05).
$reviewPath = Join-Path $PSScriptRoot 'license-review.json'
if (Test-Path $reviewPath) {
    $review = (Get-Content $reviewPath -Raw -Encoding UTF8 | ConvertFrom-Json).packages
    $sbomPath = Join-Path $OutputDirectory 'sbom-dotnet.cdx.json'
    $sbom = Get-Content $sbomPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $enriched = 0
    foreach ($c in @($sbom.components)) {
        $entry = $review.PSObject.Properties[$c.name].Value
        if ($entry -and -not $c.licenses -and @($entry.versions) -contains $c.version) {
            $lic = [pscustomobject]@{ license = [pscustomobject]@{ name = $entry.licenseName } }
            $c | Add-Member -NotePropertyName licenses -NotePropertyValue @($lic) -Force
            $props = @([pscustomobject]@{ name = 'advansys:licence-review'; value = $entry.status })
            foreach ($f in $entry.nativeFiles.PSObject.Properties) { $props += [pscustomobject]@{ name = 'advansys:native-file'; value = "$($f.Name) sha256:$($f.Value)" } }
            $c | Add-Member -NotePropertyName properties -NotePropertyValue $props -Force
            $enriched++
        }
    }
    [IO.File]::WriteAllText($sbomPath, ($sbom | ConvertTo-Json -Depth 100), (New-Object Text.UTF8Encoding($false)))
    Write-Host "Licence review applied to $enriched SBOM component(s)."
}

foreach ($p in @(@('frontend', 'sbom-frontend.cdx.json'), @('hes-simulator/control-ui', 'sbom-control-ui.cdx.json'))) {
    $dir = Join-Path $Root $p[0]
    if (-not (Test-Path (Join-Path $dir 'node_modules'))) {
        Write-Host "Skipping npm SBOM for $($p[0]): node_modules is absent (run npm ci first)."
        continue
    }
    Push-Location $dir
    try {
        $json = & npm sbom --sbom-format cyclonedx --package-lock-only
        if ($LASTEXITCODE -ne 0) { throw "npm sbom failed for $($p[0])." }
        [IO.File]::WriteAllText((Join-Path $OutputDirectory $p[1]), ($json -join "`n"), (New-Object Text.UTF8Encoding($false)))
    }
    finally { Pop-Location }
}

Get-ChildItem $OutputDirectory -File | ForEach-Object { Write-Host "$($_.Name) $($_.Length) bytes" }
