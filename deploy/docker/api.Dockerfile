# Advansys MDMS API. Multi-stage, framework-dependent publish.
# Build from the repository root: docker build -f deploy/docker/api.Dockerfile .
# SDK 10.0.300 matches the version pinned in global.json (rollForward latestPatch).
FROM mcr.microsoft.com/dotnet/sdk:10.0.300 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props global.json ./
COPY shared/ shared/
COPY backend/ backend/
COPY database/tools/ database/tools/
RUN dotnet publish backend/src/Advansys.Mdms.Api/Advansys.Mdms.Api.csproj \
    -c Release -o /app/publish --self-contained false /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
# tzdata, including Africa/Cairo for local business-day boundaries (Q-10), is part of the Microsoft .NET runtime image.
COPY deploy/docker/mdms-http-health.sh /usr/local/bin/mdms-http-health
COPY deploy/docker/admin-bootstrap.sh /usr/local/bin/mdms-admin-bootstrap
RUN sed -i 's/\r$//' /usr/local/bin/mdms-http-health /usr/local/bin/mdms-admin-bootstrap \
    && chmod 755 /usr/local/bin/mdms-http-health /usr/local/bin/mdms-admin-bootstrap
WORKDIR /app
COPY --from=build --chown=app:app /app/publish .
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_RUNNING_IN_CONTAINER=true \
    TZ=UTC
EXPOSE 8080
USER app
LABEL org.opencontainers.image.title="Advansys MDMS API" \
      org.opencontainers.image.vendor="Advansys" \
      com.advansys.mdms.publish-mode="framework-dependent"
ENTRYPOINT ["dotnet", "Advansys.Mdms.Api.dll"]
