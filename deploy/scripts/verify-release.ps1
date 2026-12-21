<#
.SYNOPSIS
  Extracts a release archive into a clean directory and verifies it.

.DESCRIPTION
  Checks:
    1. The archive extracts into one top-level folder.
    2. Every file listed in SHA256SUMS matches its SHA-256, and every extracted file is listed.
    3. RELEASE-MANIFEST.json lists the same files and records version, commit, creation time and publish mode.
    4. Forbidden content is absent: secrets and .env files, local databases, bin/obj, node_modules, dist,
       caches, TestResults, .git, .vs, and reference/.
    5. STARTUP-GUIDE.md and the deployment assets are present.
    6. With -BuildAndTest, runs the build and tests described in the startup guide that do not need Docker,
       and the frontend checks.

  Exit code 0 = PASS, 1 = FAIL.

.EXAMPLE
  pwsh deploy/scripts/verify-release.ps1 -Archive artifacts\Advansys-MDMS-0.1.0-abc123.zip
  pwsh deploy/scripts/verify-release.ps1 -Archive artifacts\Advansys-MDMS-0.1.0-abc123.zip -BuildAndTest
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Archive,
    [string]$ExtractTo,
    [switch]$BuildAndTest,
    [switch]$IncludeDockerTests,
    [switch]$KeepExtracted
)

$ErrorActionPreference = 'Stop'
$Archive = (Resolve-Path -LiteralPath $Archive).Path
if (-not $ExtractTo) {
    $ExtractTo = Join-Path ([IO.Path]::GetTempPath()) ("mdms-verify-" + [Guid]::NewGuid().ToString('N'))
}
if ((Test-Path $ExtractTo) -and (Get-ChildItem $ExtractTo -Force | Select-Object -First 1)) {
    throw "Extraction directory is not empty: $ExtractTo"
}
New-Item -ItemType Directory -Force -Path $ExtractTo | Out-Null

$failures = New-Object System.Collections.Generic.List[string]
function Report([bool]$Ok, [string]$Message) {
    if ($Ok) { Write-Host "PASS  $Message" } else { Write-Host "FAIL  $Message"; $failures.Add($Message) }
}

try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    if (Test-Path "$Archive.sha256") {
        $expected = ((Get-Content "$Archive.sha256" -Raw).Trim() -split '\s+')[0].ToLowerInvariant()
        $actual = (Get-FileHash -LiteralPath $Archive -Algorithm SHA256).Hash.ToLowerInvariant()
        Report ($expected -eq $actual) "archive checksum matches $([IO.Path]::GetFileName($Archive)).sha256"
    }

    [IO.Compression.ZipFile]::ExtractToDirectory($Archive, $ExtractTo)
    $tops = @(Get-ChildItem -Path $ExtractTo -Force)
    Report ($tops.Count -eq 1 -and $tops[0].PSIsContainer) "archive contains one top-level folder"
    $root = if ($tops.Count -eq 1 -and $tops[0].PSIsContainer) { $tops[0].FullName } else { $ExtractTo }
    Write-Host "Extracted to $root"

    $all = @(Get-ChildItem -Path $root -Recurse -File -Force | ForEach-Object {
        $_.FullName.Substring($root.Length + 1).Replace('\', '/')
    } | Sort-Object)

    # Checksums
    $sumsPath = Join-Path $root 'SHA256SUMS'
    Report (Test-Path $sumsPath) 'SHA256SUMS is present'
    if (Test-Path $sumsPath) {
        $listed = @{}
        $bad = 0
        foreach ($line in Get-Content $sumsPath) {
            if (-not $line.Trim()) { continue }
            $hash, $rel = $line -split '\s{2}', 2
            $listed[$rel] = $hash
            $path = Join-Path $root ($rel.Replace('/', [IO.Path]::DirectorySeparatorChar))
            if (-not (Test-Path -LiteralPath $path)) { Write-Host "      missing: $rel"; $bad++; continue }
            $actual = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($actual -ne $hash.ToLowerInvariant()) { Write-Host "      checksum mismatch: $rel"; $bad++ }
        }
        Report ($bad -eq 0) "all $($listed.Count) checksums in SHA256SUMS match"
        $unlisted = @($all | Where-Object { $_ -ne 'SHA256SUMS' -and -not $listed.ContainsKey($_) })
        if ($unlisted.Count) { $unlisted | ForEach-Object { Write-Host "      not listed in SHA256SUMS: $_" } }
        Report ($unlisted.Count -eq 0) 'every extracted file is listed in SHA256SUMS'
    }

    # Manifest
    $manifestPath = Join-Path $root 'RELEASE-MANIFEST.json'
    Report (Test-Path $manifestPath) 'RELEASE-MANIFEST.json is present'
    if (Test-Path $manifestPath) {
        $m = Get-Content $manifestPath -Raw | ConvertFrom-Json
        $fields = @('version', 'gitCommit', 'createdUtc', 'publishMode', 'files') | Where-Object { -not $m.$_ }
        Report ($fields.Count -eq 0) "manifest records version, commit, creation time, publish mode and file list"
        $manifestSet = @{}
        foreach ($f in $m.files) { $manifestSet[$f] = $true }
        $diff = @($all | Where-Object { -not $manifestSet.ContainsKey($_) }) + @($m.files | Where-Object { $all -notcontains $_ })
        Report ($diff.Count -eq 0) "manifest file list matches the extracted files ($($all.Count) files)"
        Write-Host "      version $($m.version), commit $($m.gitCommit), created $($m.createdUtc), publish mode $($m.publishMode)"
        $expectedName = "Advansys-MDMS-$($m.version)-$($m.gitCommitShort).zip"
        Report ([IO.Path]::GetFileName($Archive) -eq $expectedName) "archive name is versioned ($expectedName)"
    }

    # Forbidden content
    $excludedDirs = '(^|/)(\.git|\.vs|\.idea|node_modules|bin|obj|dist|dist-ssr|coverage|playwright-report|test-results|TestResults|artifacts|\.nuget|\.npm|\.cache|\.vite)(/|$)'
    $forbidden = @()
    foreach ($rel in $all) {
        $name = [IO.Path]::GetFileName($rel)
        $hit = $false
        if ($rel -match '^(reference|local|out)(/|$)') { $hit = $true }
        if ($rel -match $excludedDirs) { $hit = $true }
        if ($name -eq '.env') { $hit = $true }
        if ($name -like '.env.*' -and $name -notin @('.env.example', '.env.production', '.env.api', '.env.mock')) { $hit = $true }
        if ($name -match '(?i)\.(pfx|key|pem|p12|jks|keystore)$') { $hit = $true }
        if ($name -match '(?i)\.(mdf|ldf|ndf|bak|db|sqlite|sqlite3|mdb|accdb|dump)$') { $hit = $true }
        if ($name -eq 'appsettings.Development.local.json' -or $rel -match '(^|/)secrets/') { $hit = $true }
        if ($hit) { $forbidden += $rel }
    }
    $dirs = @(Get-ChildItem -Path $root -Recurse -Directory -Force | ForEach-Object { $_.FullName.Substring($root.Length + 1).Replace('\', '/') + '/' })
    $forbidden += @($dirs | Where-Object { $_ -match '^(reference|\.git)(/|$)' -or $_ -match $excludedDirs })
    if ($forbidden.Count) { $forbidden | Select-Object -Unique | ForEach-Object { Write-Host "      forbidden: $_" } }
    Report ($forbidden.Count -eq 0) 'no secrets, .env files, local databases, build output, dependency caches, .git or reference/ content'

    # Placeholder secrets in the example file are allowed; real-looking private keys are not.
    $keyFiles = @($all | Where-Object { $_ -match '\.(json|ya?ml|config|env\.example|ps1|sh|md|txt)$' } | Where-Object {
        $text = [IO.File]::ReadAllText((Join-Path $root $_))
        $text -match '-----BEGIN (RSA |EC |OPENSSH )?PRIVATE KEY-----'
    })
    Report ($keyFiles.Count -eq 0) 'no embedded private keys'

    foreach ($required in @(
        'STARTUP-GUIDE.md', 'docs/deployment/startup-guide.md', 'docs/deployment/windows-server-iis.md',
        'deploy/docker-compose.yml', 'deploy/.env.example', 'deploy/scripts/package-release.ps1',
        'deploy/windows/publish-windows.ps1', '.github/workflows/ci.yml', 'README.md', 'Advansys.Mdms.slnx',
        'database/generated/postgresql/SHA256SUMS', 'verify-release.ps1')) {
        Report ($all -contains $required) "contains $required"
    }

    if ($BuildAndTest) {
        Push-Location $root
        try {
            $steps = @(
                @('dotnet build', { & dotnet build Advansys.Mdms.slnx }),
                @('dbtool check', { & dotnet run --project database/tools/Advansys.Mdms.DbTool -- check }),
                @('Advansys.Data tests', { & dotnet test --project shared/tests/Advansys.Data.Tests }),
                @('Domain tests', { & dotnet test --project backend/tests/Advansys.Mdms.Domain.Tests }),
                @('HES simulator tests', { & dotnet test --project hes-simulator/tests/Advansys.HesSim.Tests })
            )
            if ($IncludeDockerTests) {
                $steps += ,@('Database tests', { & dotnet test --project database/tests/Advansys.Mdms.Database.Tests })
                $steps += ,@('Integration tests', { & dotnet test --project backend/tests/Advansys.Mdms.Integration.Tests })
            }
            foreach ($s in $steps) {
                Write-Host "== $($s[0])"
                & $s[1]
                Report ($LASTEXITCODE -eq 0) $s[0]
            }
            foreach ($ui in @(@('frontend', @('ci', 'typecheck', 'lint', 'test', 'locale:parity', 'build')), @('hes-simulator/control-ui', @('ci', 'build')))) {
                Push-Location (Join-Path $root $ui[0])
                try {
                    foreach ($cmd in $ui[1]) {
                        Write-Host "== $($ui[0]): npm $cmd"
                        if ($cmd -eq 'ci') { & npm ci --no-audit --no-fund } else { & npm run $cmd }
                        Report ($LASTEXITCODE -eq 0) "$($ui[0]): npm $cmd"
                    }
                }
                finally { Pop-Location }
            }
        }
        finally { Pop-Location }
    }
    else {
        Write-Host 'Build and test: NOT RUN (pass -BuildAndTest to run them).'
    }
}
finally {
    if (-not $KeepExtracted -and -not $BuildAndTest) {
        # Keep the extraction when tests ran so their output can be inspected.
    }
}

Write-Host ''
if ($failures.Count) {
    Write-Host "FAIL: $($failures.Count) verification check(s) failed. Extracted files: $ExtractTo"
    exit 1
}
Write-Host "PASS: release archive verified. Extracted files: $ExtractTo"
if (-not $KeepExtracted) {
    Remove-Item -LiteralPath $ExtractTo -Recurse -Force
    Write-Host 'Removed the temporary extraction directory.'
}
exit 0
