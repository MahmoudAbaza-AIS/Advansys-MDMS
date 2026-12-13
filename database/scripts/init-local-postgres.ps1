# Initialise and verify the local PostgreSQL started by deploy/docker-compose.yml.
# Usage: pwsh database/scripts/init-local-postgres.ps1 [-Database mdms]
#   Reads deploy/.env (create it with: python deploy/scripts/new-local-env.py).
#   The target database must be empty; the installer refuses an existing installation.
param([string]$Database)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$envFile = Join-Path $root 'deploy\.env'
if (-not (Test-Path $envFile)) { throw "Missing $envFile (run: python deploy/scripts/new-local-env.py)" }
Get-Content $envFile | Where-Object { $_ -match '^[A-Z_]+=' } | ForEach-Object {
    $k, $v = $_ -split '=', 2
    Set-Item -Path "Env:$k" -Value $v
}
if (-not $Database) { $Database = $env:MDMS_DB_NAME }
$cs = "Host=localhost;Port=$($env:MDMS_DB_PORT);Database=$Database;Username=$($env:MDMS_DB_SETUP_USER);Password=$($env:MDMS_DB_SETUP_PASSWORD)"
$tool = Join-Path $root 'database\tools\Advansys.Mdms.DbTool'
foreach ($step in @(@('check'), @('init', '--connection', $cs), @('verify', '--connection', $cs))) {
    & dotnet run --project $tool -- @step --root $root
    if ($LASTEXITCODE -ne 0) { throw "dbtool $($step[0]) failed with exit code $LASTEXITCODE" }
}
