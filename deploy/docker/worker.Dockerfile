# Advansys MDMS worker. Multi-stage, framework-dependent publish.
# Build from the repository root: docker build -f deploy/docker/worker.Dockerfile .
# SDK 10.0.300 matches the version pinned in global.json (rollForward latestPatch).
FROM mcr.microsoft.com/dotnet/sdk:10.0.300 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props global.json ./
COPY shared/ shared/
COPY backend/ backend/
COPY database/tools/ database/tools/
RUN dotnet publish backend/src/Advansys.Mdms.Worker/Advansys.Mdms.Worker.csproj \
    -c Release -o /app/publish --self-contained false /p:UseAppHost=false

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
LABEL org.opencontainers.image.title="Advansys MDMS Worker" \
      org.opencontainers.image.vendor="Advansys" \
      com.advansys.mdms.publish-mode="framework-dependent"
ENTRYPOINT ["dotnet", "Advansys.Mdms.Worker.dll"]
