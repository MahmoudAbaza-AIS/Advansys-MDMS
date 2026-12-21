<#
.SYNOPSIS
  Publishes the Advansys MDMS hosts and web applications for Windows Server / IIS as framework-dependent artifacts.

.DESCRIPTION
  Output layout under -OutputPath (default: artifacts\windows):
    api\           Advansys.Mdms.Api, with web.config for the ASP.NET Core Module (IIS)
    api\wwwroot\   Vue web application when -FrontendMode SameOrigin (default)
    frontend\      Vue web application for a separate IIS static site, with web.config (SPA fallback, optional reverse proxy)
    worker\        Advansys.Mdms.Worker + web.config
    hessim\        HES simulator including its control page + web.config (demo/test only)
    mockbilling\   Mock billing receiver + web.config (demo/test only)
    dbtool\        Database tool and generated scripts
    services\      Generated service registration and removal scripts
    PUBLISH-MODE.txt

  Publish mode: framework-dependent. The target server needs the .NET 10 ASP.NET Core Runtime
  (included in the ASP.NET Core Hosting Bundle for IIS).

.EXAMPLE
  pwsh deploy\windows\publish-windows.ps1
  pwsh deploy\windows\publish-windows.ps1 -FrontendMode SeparateSite -ApiProxyTarget http://localhost:5237
#>
[CmdletBinding()]
param(
    [string]$OutputPath,
    [ValidateSet('SameOrigin', 'SeparateSite')]
    [string]$FrontendMode = 'SameOrigin',
    [string]$ApiProxyTarget = 'http://localhost:5237',
    [string]$SimulatorProxyTarget = '',
    [string]$SimulatorBaseUrl = '',
    [switch]$SkipFrontend,
    [switch]$SkipControlUi,
    [switch]$SkipDemoHosts
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if (-not $OutputPath) { $OutputPath = Join-Path $root 'artifacts\windows' }
$OutputPath = [IO.Path]::GetFullPath($OutputPath)

function Invoke-Step([string]$Name, [scriptblock]$Action) {
    Write-Host "== $Name"
    & $Action
    if ($LASTEXITCODE -ne 0) { throw "$Name failed with exit code $LASTEXITCODE" }
}

function Publish-DotNet([string]$Project, [string]$Destination) {
    if (Test-Path $Destination) { Remove-Item $Destination -Recurse -Force }
    Invoke-Step "dotnet publish $Project (framework-dependent)" {
        & dotnet publish (Join-Path $root $Project) -c Release -o $Destination --self-contained false -p:UseAppHost=true --nologo
    }
}

New-Item -ItemType Directory -Force -Path $OutputPath | Out-Null

# Control page of the simulator is written into the simulator's wwwroot and must be built before publishing.
if (-not $SkipControlUi -and -not $SkipDemoHosts) {
    Push-Location (Join-Path $root 'hes-simulator\control-ui')
    try {
        Invoke-Step 'control UI: npm ci' { & npm ci --no-audit --no-fund }
        Invoke-Step 'control UI: npm run build' { & npm run build }
    }
    finally { Pop-Location }
}

Publish-DotNet 'backend\src\Advansys.Mdms.Api\Advansys.Mdms.Api.csproj' (Join-Path $OutputPath 'api')
Publish-DotNet 'backend\src\Advansys.Mdms.Worker\Advansys.Mdms.Worker.csproj' (Join-Path $OutputPath 'worker')
Publish-DotNet 'database\tools\Advansys.Mdms.DbTool\Advansys.Mdms.DbTool.csproj' (Join-Path $OutputPath 'dbtool')
if (-not $SkipDemoHosts) {
    Publish-DotNet 'hes-simulator\src\Advansys.HesSim.Service\Advansys.HesSim.Service.csproj' (Join-Path $OutputPath 'hessim')
    Publish-DotNet 'backend\src\Advansys.Mdms.MockBilling\Advansys.Mdms.MockBilling.csproj' (Join-Path $OutputPath 'mockbilling')
    if (-not (Test-Path (Join-Path $OutputPath 'hessim\wwwroot\index.html'))) {
        throw 'The simulator control page (hessim\wwwroot\index.html) is missing from the published output.'
    }
}

$generated = Join-Path $OutputPath 'dbtool\database\generated'
New-Item -ItemType Directory -Force -Path $generated | Out-Null
Copy-Item (Join-Path $root 'database\generated\*') $generated -Recurse -Force
Copy-Item (Join-Path $root 'docs\database') (Join-Path $OutputPath 'dbtool\docs\database') -Recurse -Force
Copy-Item (Join-Path $root 'Advansys.Mdms.slnx') (Join-Path $OutputPath 'dbtool\Advansys.Mdms.slnx') -Force

if (-not $SkipFrontend) {
    $frontend = Join-Path $root 'frontend'
    Push-Location $frontend
    try {
        Invoke-Step 'frontend: npm ci' { & npm ci --no-audit --no-fund }
        $previousSim = $env:VITE_SIM_BASE_URL
        $env:VITE_SIM_BASE_URL = $SimulatorBaseUrl
        try {
            Invoke-Step 'frontend: npm run build' { & npm run build }
        }
        finally { $env:VITE_SIM_BASE_URL = $previousSim }
    }
    finally { Pop-Location }

    $dist = Join-Path $frontend 'dist'
    if ($FrontendMode -eq 'SameOrigin') {
        $wwwroot = Join-Path $OutputPath 'api\wwwroot'
        if (Test-Path $wwwroot) { Remove-Item $wwwroot -Recurse -Force }
        Copy-Item $dist $wwwroot -Recurse
        Write-Host "Frontend copied to $wwwroot (served by the API, same origin)."
    }
    $site = Join-Path $OutputPath 'frontend'
    if (Test-Path $site) { Remove-Item $site -Recurse -Force }
    Copy-Item $dist $site -Recurse
}

& (Join-Path $PSScriptRoot 'new-web-config.ps1') -PublishPath $OutputPath -ApiProxyTarget $ApiProxyTarget -SimulatorProxyTarget $SimulatorProxyTarget
& (Join-Path $PSScriptRoot 'new-service-scripts.ps1') -PublishPath $OutputPath -IncludeDemoHosts:(-not $SkipDemoHosts)

$mode = @"
Advansys MDMS Windows publish
Publish mode: framework-dependent (--self-contained false). Requires the .NET 10 ASP.NET Core Runtime on the server;
for IIS, install the ASP.NET Core 10 Hosting Bundle.
Configuration: Release
Frontend mode: $FrontendMode
Created (UTC): $([DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ'))
SDK: $(dotnet --version)
"@
Set-Content -Path (Join-Path $OutputPath 'PUBLISH-MODE.txt') -Value $mode -Encoding UTF8
Write-Host "Published to $OutputPath"
Get-Content (Join-Path $OutputPath 'PUBLISH-MODE.txt')
