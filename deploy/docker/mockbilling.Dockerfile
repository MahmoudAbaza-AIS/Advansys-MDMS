# Advansys MDMS mock billing receiver (demo/test only). Multi-stage, framework-dependent publish.
# Build from the repository root: docker build -f deploy/docker/mockbilling.Dockerfile .
# SDK 10.0.300 matches the version pinned in global.json (rollForward latestPatch).
FROM mcr.microsoft.com/dotnet/sdk:10.0.300 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props global.json ./
COPY backend/src/Advansys.Mdms.MockBilling/ backend/src/Advansys.Mdms.MockBilling/
RUN dotnet publish backend/src/Advansys.Mdms.MockBilling/Advansys.Mdms.MockBilling.csproj \
    -c Release -o /app/publish --self-contained false /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
# tzdata, including Africa/Cairo, is part of the Microsoft .NET runtime image.
RUN mkdir -p /data && chown app:app /data
COPY deploy/docker/mdms-http-health.sh /usr/local/bin/mdms-http-health
RUN sed -i 's/\r$//' /usr/local/bin/mdms-http-health && chmod 755 /usr/local/bin/mdms-http-health
WORKDIR /app
COPY --from=build --chown=app:app /app/publish .
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_RUNNING_IN_CONTAINER=true \
    MockBilling__DataDirectory=/data \
    TZ=UTC
EXPOSE 8080
VOLUME ["/data"]
USER app
LABEL org.opencontainers.image.title="Advansys MDMS Mock Billing" \
      org.opencontainers.image.vendor="Advansys" \
      com.advansys.mdms.publish-mode="framework-dependent"
ENTRYPOINT ["dotnet", "Advansys.Mdms.MockBilling.dll"]
