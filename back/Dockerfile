# Backend build stage
FROM mcr.microsoft.com/dotnet/sdk:9.0@sha256:1dfdb27e9c2c345cb598925ccf6b13719ecfebea8467bd4745c23a3c108cdf84 AS build
WORKDIR /src

# Copy solution and project files first to leverage Docker layer caching
COPY Warehouse.sln .
COPY Warehouse.Api/Warehouse.Api.csproj Warehouse.Api/
COPY Warehouse.Application/Warehouse.Application.csproj Warehouse.Application/
COPY Warehouse.Contracts/Warehouse.Contracts.csproj Warehouse.Contracts/
COPY Warehouse.Domain/Warehouse.Domain.csproj Warehouse.Domain/
COPY Warehouse.Infrastructure/Warehouse.Infrastructure.csproj Warehouse.Infrastructure/
COPY Warehouse.Tests/Warehouse.Tests.csproj Warehouse.Tests/

RUN dotnet restore Warehouse.sln

# Copy the rest of the source code and publish
# We do NOT use --no-restore here because local obj/ folders copied from Windows
# may contain stale project.assets.json with Windows paths.
COPY . .
RUN dotnet publish Warehouse.Api/Warehouse.Api.csproj -c Release -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:11.0@sha256:7307feb1b08419ff3d001b9f0280fbc090f5ec31f8de3caddac5b460e9e284a9 AS runtime
WORKDIR /app

# Install curl for the health check (aspnet debian-slim ships neither curl nor wget;
# already present for the compose healthcheck, reused by HEALTHCHECK below)
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
    CMD curl --fail http://localhost:8080/health || exit 1

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://+:8080

# Run as the non-root app user provided by the base image
USER app

ENTRYPOINT ["dotnet", "Warehouse.Api.dll"]
