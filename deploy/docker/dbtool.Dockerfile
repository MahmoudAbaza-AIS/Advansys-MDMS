# Database initialization image: dbtool and the generated PostgreSQL scripts.
# Framework-dependent publish. Build from the repository root: docker build -f deploy/docker/dbtool.Dockerfile .
# `dbtool compose-init` performs the check, installation, login alignment and verification through Npgsql,
# so the image needs neither the PostgreSQL client nor packages installed from the network.
# SDK 10.0.300 matches the version pinned in global.json (rollForward latestPatch).
FROM mcr.microsoft.com/dotnet/sdk:10.0.300 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props global.json ./
COPY shared/ shared/
COPY database/tools/ database/tools/
# Advansys.Mdms.DbModel compiles the model sources from database/model.
COPY database/model/ database/model/
RUN dotnet publish database/tools/Advansys.Mdms.DbTool/Advansys.Mdms.DbTool.csproj \
    -c Release -o /app/dbtool --self-contained false /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
COPY --from=build /app/dbtool /opt/dbtool
# dbtool check compares every generated provider script and the generated database documentation with the model.
COPY database/generated/ /src/database/generated/
COPY docs/database/ /src/docs/database/
COPY Advansys.Mdms.slnx /src/Advansys.Mdms.slnx
ENV TZ=UTC
LABEL org.opencontainers.image.title="Advansys MDMS database initialization" \
      org.opencontainers.image.vendor="Advansys" \
      com.advansys.mdms.publish-mode="framework-dependent"
ENTRYPOINT ["dotnet", "/opt/dbtool/Advansys.Mdms.DbTool.dll", "compose-init", "--root", "/src"]
