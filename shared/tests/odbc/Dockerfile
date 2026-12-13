# Test image for the ODBC data path: .NET SDK + unixODBC + psqlODBC (open-source distribution packages).
# Built and run only by run-odbc-tests.sh; nothing is installed on the host.
ARG SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0
FROM ${SDK_IMAGE}
RUN apt-get update \
 && apt-get install -y --no-install-recommends unixodbc odbc-postgresql \
 && rm -rf /var/lib/apt/lists/*
