<#
.SYNOPSIS
  Creates the versioned delivery archive Advansys-MDMS-<version>-<gitsha>.zip.

.DESCRIPTION
  The archive contains the source tree, deployment assets, documentation, RELEASE-MANIFEST.json,
  SHA256SUMS and STARTUP-GUIDE.md, inside one top-level folder with the archive's base name.

  Excluded: deploy/.env and other .env files except examples, private keys and certificates, local databases,
  bin and obj output, node_modules, dist and other build output, coverage, Playwright output, TestResults,
  .git, .vs, .idea, artifacts, local folders, dependency caches and the confidential reference/ folder.

  Files come from the working tree: tracked files plus untracked files that are not ignored by Git.
  When Git is unavailable, the folder is walked with the same exclusions.

.PARAMETER OutputDirectory
  Folder for the archive. Default: artifacts in the repository root (git-ignored).

.PARAMETER Version
  Version recorded in the name and manifest. Default: <Version> from Directory.Build.props.

.EXAMPLE
  pwsh deploy/scripts/package-release.ps1 -OutputDirectory artifacts
#>
[CmdletBinding()]
param(
    [string]$OutputDirectory,
    [string]$Version,
    [string]$Root
)

$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }
$Root = (Resolve-Path $Root).Path
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $Root 'artifacts' }
if (-not [IO.Path]::IsPathRooted($OutputDirectory)) { $OutputDirectory = Join-Path (Get-Location).Path $OutputDirectory }
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$OutputDirectory = (Resolve-Path $OutputDirectory).Path

if (-not $Version) {
    [xml]$props = Get-Content (Join-Path $Root 'Directory.Build.props') -Raw
    $Version = [string]($props.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1)
    if (-not $Version) { $Version = '0.0.0' }
}
if ($Version -notmatch '^[0-9A-Za-z][0-9A-Za-z.\-+]*$') { throw "Invalid version '$Version'." }

$sha = 'nogit'
$dirty = $false
$gitAvailable = $false
if ((Get-Command git -ErrorAction SilentlyContinue) -and (Test-Path (Join-Path $Root '.git'))) {
    $gitAvailable = $true
    $sha = (& git -C $Root rev-parse --short=12 HEAD).Trim()
    $status = & git -C $Root status --porcelain --untracked-files=normal
    $dirty = [bool]$status
}

# Exclusion rules, applied to forward-slash relative paths.
$excludedDirs = '(^|/)(\.git|\.vs|\.idea|node_modules|bin|obj|dist|dist-ssr|coverage|playwright-report|test-results|TestResults|artifacts|\.nuget|\.npm|\.cache|\.vite|\.parcel-cache)(/|$)'
$excludedTop = '^(reference|local|out)(/|$)'
function Test-Excluded([string]$rel) {
    if ($rel -match $excludedTop) { return $true }
    if ($rel -match $excludedDirs) { return $true }
    $name = [IO.Path]::GetFileName($rel)
    if ($name -eq '.env') { return $true }
    if ($name -like '.env.*' -and $name -notin @('.env.example', '.env.production', '.env.api', '.env.mock')) { return $true }
    if ($name -match '(?i)\.(pfx|key|pem|p12|jks|keystore|snk)$') { return $true }
    if ($name -match '(?i)\.(mdf|ldf|ndf|bak|db|sqlite|sqlite3|mdb|accdb|dump)$') { return $true }
    if ($name -match '(?i)(\.log|\.trx|\.user|\.suo)$') { return $true }
    if ($name -eq 'appsettings.Development.local.json') { return $true }
    if ($rel -match '(^|/)secrets/') { return $true }
    if ($name -match '^Advansys-MDMS-.*\.zip(\.sha256)?$') { return $true }
    return $false
}

$candidates = New-Object System.Collections.Generic.List[string]
if ($gitAvailable) {
    $list = & git -C $Root -c core.quotepath=false ls-files --cached --others --exclude-standard
    foreach ($f in $list) { if ($f) { $candidates.Add($f.Replace('\', '/')) } }
}
else {
    Get-ChildItem -Path $Root -Recurse -File -Force | ForEach-Object {
        $candidates.Add($_.FullName.Substring($Root.Length + 1).Replace('\', '/'))
    }
}

$files = @($candidates | Sort-Object -Unique | Where-Object {
    -not (Test-Excluded $_) -and (Test-Path -LiteralPath (Join-Path $Root $_) -PathType Leaf)
})
if ($files.Count -eq 0) { throw 'No files selected for the archive.' }

$baseName = "Advansys-MDMS-$Version-$sha"
$zipPath = Join-Path $OutputDirectory "$baseName.zip"
$stageParent = Join-Path ([IO.Path]::GetTempPath()) ("mdms-release-" + [Guid]::NewGuid().ToString('N'))
$stage = Join-Path $stageParent $baseName
New-Item -ItemType Directory -Force -Path $stage | Out-Null

try {
    foreach ($rel in $files) {
        $dest = Join-Path $stage ($rel.Replace('/', [IO.Path]::DirectorySeparatorChar))
        $dir = Split-Path -Parent $dest
        if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
        Copy-Item -LiteralPath (Join-Path $Root ($rel.Replace('/', [IO.Path]::DirectorySeparatorChar))) -Destination $dest -Force
    }

    $guide = Join-Path $Root 'docs\deployment\startup-guide.md'
    if (-not (Test-Path $guide)) { throw "Startup guide missing: $guide" }
    Copy-Item $guide (Join-Path $stage 'STARTUP-GUIDE.md') -Force

    foreach ($v in @('deploy\scripts\verify-release.ps1', 'deploy\scripts\verify-release.sh')) {
        $src = Join-Path $Root $v
        if (Test-Path $src) { Copy-Item $src (Join-Path $stage ([IO.Path]::GetFileName($v))) -Force }
    }

    $contentFiles = @(Get-ChildItem -Path $stage -Recurse -File -Force | ForEach-Object {
        $_.FullName.Substring($stage.Length + 1).Replace('\', '/')
    } | Sort-Object)

    $forbiddenInStage = @($contentFiles | Where-Object { Test-Excluded $_ })
    if ($forbiddenInStage.Count) { throw "Forbidden files reached the staging folder: $($forbiddenInStage -join ', ')" }

    $manifestFiles = @($contentFiles) + @('RELEASE-MANIFEST.json', 'SHA256SUMS') | Sort-Object
    $manifest = [ordered]@{
        product       = 'Advansys MDMS'
        version       = $Version
        gitCommit     = $(if ($gitAvailable) { (& git -C $Root rev-parse HEAD).Trim() } else { 'unknown' })
        gitCommitShort = $sha
        workingTreeDirty = $dirty
        createdUtc    = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
        archive       = "$baseName.zip"
        publishMode   = 'framework-dependent'
        publishModeDetail = '.NET hosts are published with --self-contained false and require the .NET 10 ASP.NET Core Runtime. Container images use the Microsoft .NET 10 runtime images.'
        targetFramework = 'net10.0'
        startupGuide  = 'STARTUP-GUIDE.md'
        checksums     = 'SHA256SUMS'
        fileCount     = $manifestFiles.Count
        files         = $manifestFiles
    }
    $json = $manifest | ConvertTo-Json -Depth 4
    [IO.File]::WriteAllText((Join-Path $stage 'RELEASE-MANIFEST.json'), $json + "`n", (New-Object Text.UTF8Encoding($false)))

    $sumLines = New-Object System.Collections.Generic.List[string]
    Get-ChildItem -Path $stage -Recurse -File -Force | Sort-Object { $_.FullName.Substring($stage.Length + 1).Replace('\', '/') } | ForEach-Object {
        $rel = $_.FullName.Substring($stage.Length + 1).Replace('\', '/')
        $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        $sumLines.Add("$hash  $rel")
    }
    [IO.File]::WriteAllText((Join-Path $stage 'SHA256SUMS'), (($sumLines -join "`n") + "`n"), (New-Object Text.UTF8Encoding($false)))

    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zipStream = [IO.File]::Open($zipPath, [IO.FileMode]::CreateNew)
    try {
        $archive = New-Object IO.Compression.ZipArchive($zipStream, [IO.Compression.ZipArchiveMode]::Create)
        try {
            Get-ChildItem -Path $stage -Recurse -File -Force | Sort-Object FullName | ForEach-Object {
                $entryName = "$baseName/" + $_.FullName.Substring($stage.Length + 1).Replace('\', '/')
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName, $entryName, [IO.Compression.CompressionLevel]::Optimal)
            }
        }
        finally { $archive.Dispose() }
    }
    finally { $zipStream.Dispose() }

    $zipHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText("$zipPath.sha256", "$zipHash  $baseName.zip`n", (New-Object Text.UTF8Encoding($false)))

    Write-Host "Created $zipPath"
    Write-Host "SHA256  $zipHash"
    Write-Host "Version $Version, commit $sha, dirty working tree: $dirty, files: $($sumLines.Count + 1)"
    Write-Host "Publish mode: framework-dependent"
}
finally {
    if (Test-Path $stageParent) { Remove-Item $stageParent -Recurse -Force }
}
