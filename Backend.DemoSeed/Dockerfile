# syntax=docker/dockerfile:1
#
# BaoMart demo data tool (Backend.DemoSeed) - multi-stage build, used only by compose.demo.yaml.
#
# Build from the repository root:
#   docker build -f Backend.DemoSeed/Dockerfile -t baomart-demo-seed .
#
# Configuration is supplied at run time (see Backend.DemoSeed/Program.cs):
#   ConnectionStrings__DefaultConnection   application login to a database named BaoMartDemo*
#   BAOMART_DEMO_ADMIN_CONNECTION          optional administrator login to the same demo server
# The tool refuses every database whose name does not start with "BaoMartDemo".

# ---------- Stage 1: restore and publish ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY NuGet.Config ./
COPY Backend/Backend.csproj Backend/
COPY Backend.DemoSeed/Backend.DemoSeed.csproj Backend.DemoSeed/
RUN dotnet restore Backend.DemoSeed/Backend.DemoSeed.csproj --configfile NuGet.Config

COPY Backend/ Backend/
COPY Backend.DemoSeed/ Backend.DemoSeed/
RUN dotnet publish Backend.DemoSeed/Backend.DemoSeed.csproj \
        --configuration Release \
        --no-restore \
        --output /app/publish \
        -p:UseAppHost=false

# ---------- Stage 2: runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

# tzdata provides Asia/Ho_Chi_Minh, the store time zone used for the demo calendar and by the services.
RUN apt-get update \
    && apt-get install -y --no-install-recommends tzdata \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build --chown=root:root /app/publish ./

USER $APP_UID

ENTRYPOINT ["dotnet", "Backend.DemoSeed.dll"]
