# Advansys HES simulator with its Vue control page. Multi-stage, framework-dependent publish.
# Build from the repository root: docker build -f deploy/docker/hessim.Dockerfile .
FROM node:22-bookworm-slim AS control-ui
WORKDIR /ui/hes-simulator/control-ui
COPY hes-simulator/control-ui/package.json hes-simulator/control-ui/package-lock.json ./
RUN npm ci
COPY hes-simulator/control-ui/ ./
RUN npm run build

# SDK 10.0.300 matches the version pinned in global.json (rollForward latestPatch).
FROM mcr.microsoft.com/dotnet/sdk:10.0.300 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props global.json ./
COPY shared/ shared/
COPY backend/src/Advansys.Mdms.Domain/ backend/src/Advansys.Mdms.Domain/
COPY hes-simulator/src/ hes-simulator/src/
COPY --from=control-ui /ui/hes-simulator/src/Advansys.HesSim.Service/wwwroot/ hes-simulator/src/Advansys.HesSim.Service/wwwroot/
RUN dotnet publish hes-simulator/src/Advansys.HesSim.Service/Advansys.HesSim.Service.csproj \
    -c Release -o /app/publish --self-contained false /p:UseAppHost=false \
    && test -f /app/publish/wwwroot/index.html

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
# tzdata, including Africa/Cairo, is part of the Microsoft .NET runtime image.
COPY deploy/docker/mdms-http-health.sh /usr/local/bin/mdms-http-health
RUN sed -i 's/\r$//' /usr/local/bin/mdms-http-health && chmod 755 /usr/local/bin/mdms-http-health
WORKDIR /app
COPY --from=build --chown=app:app /app/publish .
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_RUNNING_IN_CONTAINER=true \
    TZ=UTC
EXPOSE 8080
USER app
LABEL org.opencontainers.image.title="Advansys HES Simulator" \
      org.opencontainers.image.vendor="Advansys" \
      com.advansys.mdms.publish-mode="framework-dependent"
ENTRYPOINT ["dotnet", "hessim.dll"]
