<#
.SYNOPSIS
  Generates Windows service registration and removal scripts next to the published artifacts.

.DESCRIPTION
  Writes <PublishPath>\services\register-services.ps1 and unregister-services.ps1.
  The generated registration script uses sc.exe to create the services, sets delayed automatic start and
  restart-on-failure recovery, and stores per-service configuration as environment variables in the service
  registry key. Secrets are read at registration time from an environment file and are not embedded in the script.
  Nothing is registered by generating these files.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$PublishPath,
    [switch]$IncludeDemoHosts
)

$ErrorActionPreference = 'Stop'
$PublishPath = [IO.Path]::GetFullPath($PublishPath)
$services = Join-Path $PublishPath 'services'
New-Item -ItemType Directory -Force -Path $services | Out-Null

$register = @'
<#
  Registers Advansys MDMS Windows services with sc.exe.
  Run from an elevated PowerShell prompt (Windows PowerShell 5.1 or PowerShell 7).

    .\register-services.ps1 -EnvFile C:\mdms\config\mdms.env
    .\register-services.ps1 -EnvFile C:\mdms\config\mdms.env -IncludeDemoHosts
    .\register-services.ps1 -EnvFile C:\mdms\config\mdms.env -ServiceAccount 'DOMAIN\svc-mdms' -ServiceAccountPassword (Read-Host -AsSecureString)

  The environment file uses KEY=VALUE lines, like deploy/.env. Recognized keys:
    MDMS_DB_HOST, MDMS_DB_PORT, MDMS_DB_NAME, MDMS_APP_DB_PASSWORD, MDMS_HES_DB_PASSWORD,
    MDMS_JWT_SIGNING_KEY, MDMS_AUTH_MODE, MDMS_OIDC_AUTHORITY, MDMS_OIDC_CLIENT_ID, MDMS_OIDC_REQUIRE_HTTPS,
    MDMS_BILLING_BASE_URL, MDMS_BILLING_API_KEY, MDMS_SIM_API_KEY, MDMS_ENVIRONMENT,
    MDMS_API_URL, MDMS_WORKER_URL, MDMS_SIM_URL, MDMS_BILLING_URL
  Values are stored in HKLM\SYSTEM\CurrentControlSet\Services\<name>\Environment. Restrict access to that
  server to administrators and the service accounts.
  The API is normally hosted by IIS; pass -IncludeApi to run it as a Windows service instead.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$EnvFile,
    [string]$InstallRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$ServiceAccount = 'NT AUTHORITY\NetworkService',
    [securestring]$ServiceAccountPassword,
    [switch]$IncludeApi,
    [switch]$IncludeDemoHosts,
    [switch]$Start
)

$ErrorActionPreference = 'Stop'
$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run this script from an elevated PowerShell prompt.'
}
if (-not (Test-Path $EnvFile)) { throw "Environment file not found: $EnvFile" }

$cfg = @{}
Get-Content $EnvFile | ForEach-Object {
    $line = $_.Trim()
    if ($line -and -not $line.StartsWith('#') -and $line.Contains('=')) {
        $k, $v = $line -split '=', 2
        $cfg[$k.Trim()] = $v.Trim().Trim('"')
    }
}
function Get-Cfg([string]$Key, [string]$Default = '') {
    if ($cfg.ContainsKey($Key) -and $cfg[$Key] -ne '') { return $cfg[$Key] }
    return $Default
}
function ConvertTo-ConnValue([string]$Value) { return "'" + $Value.Replace("'", "''") + "'" }

$dbHost = Get-Cfg 'MDMS_DB_HOST' 'localhost'
$dbPort = Get-Cfg 'MDMS_DB_PORT' '5432'
$dbName = Get-Cfg 'MDMS_DB_NAME' 'mdms'
$environment = Get-Cfg 'MDMS_ENVIRONMENT' 'Production'
$appCs = "Host=$dbHost;Port=$dbPort;Database=$dbName;Username=mdms_app;Password=$(ConvertTo-ConnValue (Get-Cfg 'MDMS_APP_DB_PASSWORD'))"
$hesCs = "Host=$dbHost;Port=$dbPort;Database=$dbName;Username=mdms_hes;Password=$(ConvertTo-ConnValue (Get-Cfg 'MDMS_HES_DB_PASSWORD'))"

$plainPassword = $null
if ($ServiceAccountPassword) {
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($ServiceAccountPassword)
    try { $plainPassword = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }
}

$definitions = @()
if ($IncludeApi) {
    $definitions += @{
        Name = 'AdvansysMdmsApi'; Display = 'Advansys MDMS API'; Exe = 'api\Advansys.Mdms.Api.exe'
        Description = 'Advansys MDMS REST API.'
        Env = @(
            "ASPNETCORE_ENVIRONMENT=$environment",
            "ASPNETCORE_URLS=$(Get-Cfg 'MDMS_API_URL' 'http://127.0.0.1:5237')",
            'Mdms__Database__Provider=PostgreSql',
            "Mdms__Database__ConnectionString=$appCs",
            "Mdms__Auth__Mode=$(Get-Cfg 'MDMS_AUTH_MODE' 'Jwt')",
            "Mdms__Auth__SigningKey=$(Get-Cfg 'MDMS_JWT_SIGNING_KEY')",
            "Mdms__Auth__Authority=$(Get-Cfg 'MDMS_OIDC_AUTHORITY')",
            "Mdms__Auth__ClientId=$(Get-Cfg 'MDMS_OIDC_CLIENT_ID' 'mdms-web')",
            "Mdms__Auth__RequireHttpsMetadata=$(Get-Cfg 'MDMS_OIDC_REQUIRE_HTTPS' 'true')"
        )
    }
}
$definitions += @{
    Name = 'AdvansysMdmsWorker'; Display = 'Advansys MDMS Worker'; Exe = 'worker\Advansys.Mdms.Worker.exe'
    Description = 'Advansys MDMS background worker: ingestion, VEE, usage and billing delivery.'
    Env = @(
        "DOTNET_ENVIRONMENT=$environment",
        "ASPNETCORE_ENVIRONMENT=$environment",
        "ASPNETCORE_URLS=$(Get-Cfg 'MDMS_WORKER_URL' 'http://127.0.0.1:5238')",
        'Mdms__Database__Provider=PostgreSql',
        "Mdms__Database__ConnectionString=$appCs",
        "Mdms__Worker__BillingBaseUrl=$(Get-Cfg 'MDMS_BILLING_BASE_URL')",
        "Mdms__Worker__BillingApiKey=$(Get-Cfg 'MDMS_BILLING_API_KEY')",
        "Mdms__Worker__WorkerId=$env:COMPUTERNAME-worker"
    )
}
if ($IncludeDemoHosts) {
    if ($environment -eq 'Production') {
        Write-Warning 'Demo hosts requested while MDMS_ENVIRONMENT=Production. The simulator refuses Production unless Simulator:AllowInProduction=true. Do not use demo hosts against production data.'
    }
    $definitions += @{
        Name = 'AdvansysHesSim'; Display = 'Advansys HES Simulator'; Exe = 'hessim\hessim.exe'
        Description = 'Advansys HES simulator (demo and test only).'
        Env = @(
            'ASPNETCORE_ENVIRONMENT=Development',
            "ASPNETCORE_URLS=$(Get-Cfg 'MDMS_SIM_URL' 'http://127.0.0.1:5080')",
            'Simulator__AllowInProduction=false',
            'Simulator__Database__Provider=PostgreSql',
            "Simulator__Database__ConnectionString=$hesCs",
            "Simulator__ApiKey=$(Get-Cfg 'MDMS_SIM_API_KEY')"
        )
    }
    $definitions += @{
        Name = 'AdvansysMdmsMockBilling'; Display = 'Advansys MDMS Mock Billing'; Exe = 'mockbilling\Advansys.Mdms.MockBilling.exe'
        Description = 'Advansys MDMS mock billing receiver (demo and test only).'
        Env = @(
            'ASPNETCORE_ENVIRONMENT=Development',
            "ASPNETCORE_URLS=$(Get-Cfg 'MDMS_BILLING_URL' 'http://127.0.0.1:5183')",
            "MockBilling__DataDirectory=$(Join-Path $InstallRoot 'mockbilling\data')",
            "MockBilling__ApiKey=$(Get-Cfg 'MDMS_BILLING_API_KEY')"
        )
    }
}

foreach ($d in $definitions) {
    $exe = Join-Path $InstallRoot $d.Exe
    if (-not (Test-Path $exe)) { throw "Executable not found: $exe" }
    $name = $d.Name
    $existing = Get-Service -Name $name -ErrorAction SilentlyContinue
    if ($existing) {
        Write-Host "Service $name exists; updating its configuration."
        if ($existing.Status -ne 'Stopped') { Stop-Service -Name $name -Force }
        & sc.exe config $name binPath= "`"$exe`"" start= delayed-auto | Out-Null
    }
    else {
        $scArgs = @('create', $name, 'binPath=', "`"$exe`"", 'start=', 'delayed-auto', 'DisplayName=', $d.Display, 'obj=', $ServiceAccount)
        if ($plainPassword) { $scArgs += @('password=', $plainPassword) }
        & sc.exe @scArgs
        if ($LASTEXITCODE -ne 0) { throw "sc.exe create $name failed with exit code $LASTEXITCODE" }
    }
    if ($existing -and $plainPassword) {
        & sc.exe config $name obj= $ServiceAccount password= $plainPassword | Out-Null
    }
    elseif ($existing) {
        & sc.exe config $name obj= $ServiceAccount | Out-Null
    }
    & sc.exe description $name $d.Description | Out-Null
    # Recovery: restart after 60 s on the first and second failure, then after 120 s; reset the counter after one day.
    & sc.exe failure $name reset= 86400 actions= restart/60000/restart/60000/restart/120000 | Out-Null
    & sc.exe failureflag $name 1 | Out-Null

    $key = "HKLM:\SYSTEM\CurrentControlSet\Services\$name"
    $values = @($d.Env | Where-Object { $_ -notmatch '=$' })
    New-ItemProperty -Path $key -Name 'Environment' -PropertyType MultiString -Value $values -Force | Out-Null
    Write-Host "Configured $name ($($values.Count) environment variables)."

    # The service account needs read/execute on its folder; mock billing also writes its data folder.
    $folder = Split-Path -Parent $exe
    & icacls $folder /grant "${ServiceAccount}:(OI)(CI)RX" /T /Q | Out-Null
    if ($name -eq 'AdvansysMdmsMockBilling') {
        $data = Join-Path $folder 'data'
        New-Item -ItemType Directory -Force -Path $data | Out-Null
        & icacls $data /grant "${ServiceAccount}:(OI)(CI)M" /T /Q | Out-Null
    }

    if ($Start) {
        Start-Service -Name $name
        Write-Host "Started $name."
    }
}

Write-Host 'Done. Check health endpoints as described in docs/deployment/windows-server-iis.md.'
'@

$unregister = @'
<#
  Stops and removes the Advansys MDMS Windows services. Published files and data are left in place.
  Run from an elevated PowerShell prompt.
#>
[CmdletBinding()]
param([switch]$IncludeDemoHosts)

$ErrorActionPreference = 'Stop'
$names = @('AdvansysMdmsWorker', 'AdvansysMdmsApi')
if ($IncludeDemoHosts) { $names += @('AdvansysHesSim', 'AdvansysMdmsMockBilling') }
foreach ($name in $names) {
    $svc = Get-Service -Name $name -ErrorAction SilentlyContinue
    if (-not $svc) { Write-Host "$name is not installed."; continue }
    if ($svc.Status -ne 'Stopped') { Stop-Service -Name $name -Force }
    & sc.exe delete $name
    if ($LASTEXITCODE -ne 0) { throw "sc.exe delete $name failed with exit code $LASTEXITCODE" }
}
'@

$utf8Bom = New-Object Text.UTF8Encoding($true)
[IO.File]::WriteAllText((Join-Path $services 'register-services.ps1'), ($register -replace "`r?`n", "`r`n"), $utf8Bom)
[IO.File]::WriteAllText((Join-Path $services 'unregister-services.ps1'), ($unregister -replace "`r?`n", "`r`n"), $utf8Bom)
Write-Host "wrote $(Join-Path $services 'register-services.ps1')"
Write-Host "wrote $(Join-Path $services 'unregister-services.ps1')"
if (-not $IncludeDemoHosts) {
    Write-Host 'Demo host service definitions are included in the generated script and are registered only with -IncludeDemoHosts.'
}
