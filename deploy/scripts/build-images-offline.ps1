<#
.SYNOPSIS
  Builds the Compose images from applications published on this machine, using only base images already present locally.

.DESCRIPTION
  The Dockerfiles in deploy/docker download build images (the .NET SDK, Node.js) and runtime images from public
  registries. Where registry access is unavailable, this script publishes the .NET hosts and builds the web
  applications with the local SDK and Node.js, then packages that output into runtime images built from local base
  images with --pull=false and --network=none.

  The images receive the names that deploy/docker-compose.yml expects (advansys-mdms/<service>:local) and the label
  com.advansys.mdms.image-build="host-publish (offline local verification)".
  Start the stack afterwards with --no-build --pull never.

  Local base images used:
    mcr.microsoft.com/dotnet/aspnet:10.0   API, worker, simulator, mock billing, dbtool
    nginx:1.27-alpine                      frontend (deploy/docker/frontend.Dockerfile names nginx:1.28-alpine)
    node:22-alpine                         demo seed

.EXAMPLE
  powershell -File deploy/scripts/build-images-offline.ps1
  docker compose -p advansys-mdms-stack -f deploy/docker-compose.yml -f deploy/docker-compose.isolated.yml --env-file <env-file> --profile demo up -d --no-build --pull never
#>
[CmdletBinding()]
param(
    [string]$Tag = 'local',
    [string]$ContextDirectory
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if (-not $ContextDirectory) { $ContextDirectory = Join-Path ([IO.Path]::GetTempPath()) 'mdms-offline-images' }
if (Test-Path $ContextDirectory) { Remove-Item $ContextDirectory -Recurse -Force }
New-Item -ItemType Directory -Force -Path $ContextDirectory | Out-Null

function Invoke-Step([string]$Name, [scriptblock]$Action) {
    Write-Host "== $Name"
    & $Action
    if ($LASTEXITCODE -ne 0) { throw "$Name failed with exit code $LASTEXITCODE" }
}

foreach ($image in 'mcr.microsoft.com/dotnet/aspnet:10.0', 'nginx:1.27-alpine', 'node:22-alpine') {
    docker image inspect $image *> $null
    if ($LASTEXITCODE -ne 0) {
        if ($image -eq 'mcr.microsoft.com/dotnet/aspnet:10.0') {
            docker image inspect 'mcr.microsoft.com/dotnet/aspnet:latest' *> $null
            if ($LASTEXITCODE -eq 0) {
                docker tag 'mcr.microsoft.com/dotnet/aspnet:latest' $image
                continue
            }
        }
        throw "Base image $image is not present locally."
    }
}

Push-Location (Join-Path $root 'hes-simulator\control-ui')
try { Invoke-Step 'control UI build' { npm run build } } finally { Pop-Location }

$projects = [ordered]@{
    api         = 'backend/src/Advansys.Mdms.Api/Advansys.Mdms.Api.csproj'
    worker      = 'backend/src/Advansys.Mdms.Worker/Advansys.Mdms.Worker.csproj'
    mockbilling = 'backend/src/Advansys.Mdms.MockBilling/Advansys.Mdms.MockBilling.csproj'
    hessim      = 'hes-simulator/src/Advansys.HesSim.Service/Advansys.HesSim.Service.csproj'
    dbtool      = 'database/tools/Advansys.Mdms.DbTool/Advansys.Mdms.DbTool.csproj'
}
foreach ($service in $projects.Keys) {
    # Use a distinct variable name: Invoke-Step has a parameter named $Name, and PowerShell variable names ignore case.
    $projectPath = Join-Path $root $projects[$service]
    $publishPath = Join-Path $ContextDirectory $service
    Invoke-Step "publish $service (framework-dependent)" {
        dotnet publish $projectPath -c Release -o $publishPath --self-contained false '-p:UseAppHost=false' --nologo -v q
    }
}
if (-not (Test-Path (Join-Path $ContextDirectory 'hessim\wwwroot\index.html'))) { throw 'The simulator control page is missing from the published simulator output.' }

Push-Location (Join-Path $root 'frontend')
try {
    $env:VITE_API_MODE = 'real'
    $env:VITE_SIM_BASE_URL = '/sim'
    Invoke-Step 'frontend build' { npm run build }
}
finally {
    Remove-Item Env:VITE_API_MODE -ErrorAction SilentlyContinue
    Remove-Item Env:VITE_SIM_BASE_URL -ErrorAction SilentlyContinue
    Pop-Location
}
Copy-Item (Join-Path $root 'frontend\dist') (Join-Path $ContextDirectory 'frontend') -Recurse
New-Item -ItemType Directory -Force -Path (Join-Path $ContextDirectory 'database'), (Join-Path $ContextDirectory 'docs'), (Join-Path $ContextDirectory 'deploy\docker'), (Join-Path $ContextDirectory 'deploy\nginx') | Out-Null
Copy-Item (Join-Path $root 'database\generated') (Join-Path $ContextDirectory 'database\generated') -Recurse
Copy-Item (Join-Path $root 'docs\database') (Join-Path $ContextDirectory 'docs\database') -Recurse
Copy-Item (Join-Path $root 'Advansys.Mdms.slnx') $ContextDirectory
Copy-Item (Join-Path $root 'deploy\docker\*.sh'), (Join-Path $root 'deploy\docker\seed-demo.mjs') (Join-Path $ContextDirectory 'deploy\docker')
Copy-Item (Join-Path $root 'deploy\nginx\default.conf.template') (Join-Path $ContextDirectory 'deploy\nginx')
Copy-Item (Join-Path $root 'deploy\docker\frontend-listen.sh') (Join-Path $ContextDirectory 'deploy\docker')

$label = 'LABEL com.advansys.mdms.image-build="host-publish (offline local verification)" com.advansys.mdms.publish-mode="framework-dependent"'
$health = @'
COPY deploy/docker/mdms-http-health.sh /usr/local/bin/mdms-http-health
RUN sed -i 's/\r$//' /usr/local/bin/mdms-http-health && chmod 755 /usr/local/bin/mdms-http-health
'@
$files = @{}
$files['api'] = @"
FROM mcr.microsoft.com/dotnet/aspnet:10.0
$health
COPY deploy/docker/admin-bootstrap.sh /usr/local/bin/mdms-admin-bootstrap
RUN sed -i 's/\r`$//' /usr/local/bin/mdms-admin-bootstrap && chmod 755 /usr/local/bin/mdms-admin-bootstrap
WORKDIR /app
COPY --chown=app:app api/ .
ENV ASPNETCORE_URLS=http://+:8080 DOTNET_RUNNING_IN_CONTAINER=true TZ=UTC
EXPOSE 8080
USER app
$label
ENTRYPOINT ["dotnet", "Advansys.Mdms.Api.dll"]
"@
foreach ($svc in @(@('worker', 'Advansys.Mdms.Worker.dll'), @('hessim', 'hessim.dll'))) {
    $files[$svc[0]] = @"
FROM mcr.microsoft.com/dotnet/aspnet:10.0
$health
WORKDIR /app
COPY --chown=app:app $($svc[0])/ .
ENV ASPNETCORE_URLS=http://+:8080 DOTNET_RUNNING_IN_CONTAINER=true TZ=UTC
EXPOSE 8080
USER app
$label
ENTRYPOINT ["dotnet", "$($svc[1])"]
"@
}
$files['mockbilling'] = @"
FROM mcr.microsoft.com/dotnet/aspnet:10.0
$health
RUN mkdir -p /data && chown app:app /data
WORKDIR /app
COPY --chown=app:app mockbilling/ .
ENV ASPNETCORE_URLS=http://+:8080 DOTNET_RUNNING_IN_CONTAINER=true MockBilling__DataDirectory=/data TZ=UTC
EXPOSE 8080
VOLUME ["/data"]
USER app
$label
ENTRYPOINT ["dotnet", "Advansys.Mdms.MockBilling.dll"]
"@
$files['dbtool'] = @"
FROM mcr.microsoft.com/dotnet/aspnet:10.0
COPY dbtool/ /opt/dbtool/
COPY database/generated/ /src/database/generated/
COPY docs/database/ /src/docs/database/
COPY Advansys.Mdms.slnx /src/Advansys.Mdms.slnx
ENV TZ=UTC
$label
ENTRYPOINT ["dotnet", "/opt/dbtool/Advansys.Mdms.DbTool.dll", "compose-init", "--root", "/src"]
"@
$files['frontend'] = @"
FROM nginx:1.27-alpine
COPY deploy/nginx/default.conf.template /etc/nginx/templates/default.conf.template
COPY deploy/docker/frontend-listen.sh /docker-entrypoint.d/30-mdms-listen.sh
RUN sed -i 's/\r`$//' /docker-entrypoint.d/30-mdms-listen.sh && chmod 755 /docker-entrypoint.d/30-mdms-listen.sh
COPY frontend/ /usr/share/nginx/html/
ENV MDMS_API_UPSTREAM=api:8080 MDMS_SIM_UPSTREAM=hessim:8080 MDMS_KEYCLOAK_UPSTREAM=keycloak:8080 MDMS_WEB_PORT=8088 NGINX_ENVSUBST_FILTER=^MDMS_
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=5s --retries=6 CMD wget -q -O /dev/null http://127.0.0.1:8080/healthz || exit 1
$label
"@
$files['demo-seed'] = @"
FROM node:22-alpine
COPY deploy/docker/seed-demo.mjs /opt/mdms/seed-demo.mjs
RUN sed -i 's/\r`$//' /opt/mdms/seed-demo.mjs
ENV TZ=UTC
USER node
$label
ENTRYPOINT ["node", "/opt/mdms/seed-demo.mjs"]
"@

foreach ($imageName in $files.Keys) {
    $dockerfile = Join-Path $ContextDirectory "$imageName.Dockerfile"
    $imageTag = "advansys-mdms/${imageName}:$Tag"
    [IO.File]::WriteAllText($dockerfile, ($files[$imageName] -replace "`r`n", "`n"), (New-Object Text.UTF8Encoding($false)))
    Invoke-Step "image $imageTag" {
        docker build --pull=false --network=none -f $dockerfile -t $imageTag $ContextDirectory
    }
}
Write-Host "Built $($files.Count) images tagged $Tag from host-published output."
