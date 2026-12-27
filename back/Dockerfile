# Backend build stage
FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:d50f6bd1a60bcc7a16eb0ea542e5663a7ddba5308a35f106c53e5c4465873831 AS build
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
FROM mcr.microsoft.com/dotnet/aspnet:9.0@sha256:22db800f670f4c21327f463df2a0bc8f0947b44f58c13e582ab4ed7e34310f3e AS runtime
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
