# syntax=docker/dockerfile:1
#
# BaoMart Backend (ASP.NET Core 10) - multi-stage build.
#
# Build from the repository root (the build context must contain NuGet.Config and Backend/):
#   docker build -f Backend/Dockerfile -t baomart-backend .
#
# Runtime configuration is supplied only at run time through environment variables, never in this file:
#   ConnectionStrings__DefaultConnection   (secret: SQL login BaoMartApp, never sa)
#   Jwt__SigningKey                        (secret: Base64, at least 32 bytes)
#   ASPNETCORE_ENVIRONMENT                 (Production when not set)
# The image does not run EF Core migrations or Backend.Seed.

# ---------- Stage 1: restore and publish ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so the package layer is cached while only source files change.
COPY NuGet.Config ./
COPY Backend/Backend.csproj Backend/
RUN dotnet restore Backend/Backend.csproj --configfile NuGet.Config

COPY Backend/ Backend/
RUN dotnet publish Backend/Backend.csproj \
        --configuration Release \
        --no-restore \
        --output /app/publish \
        -p:UseAppHost=false

# ---------- Stage 2: runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

# tzdata provides the IANA zone Asia/Ho_Chi_Minh used by the sales and receiving services.
RUN apt-get update \
    && apt-get install -y --no-install-recommends tzdata \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build --chown=root:root /app/publish ./

# HTTP only inside the container; TLS, if needed, is terminated in front of it (e.g. the Nginx container).
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

# Non-root user provided by the official .NET images (APP_UID, default 1654).
USER $APP_UID

ENTRYPOINT ["dotnet", "Backend.dll"]
