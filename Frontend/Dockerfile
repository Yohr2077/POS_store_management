# syntax=docker/dockerfile:1
#
# BaoMart Frontend (React 18 + Vite) - multi-stage build.
#
# Build from the repository root:
#   docker build -f Frontend/Dockerfile -t baomart-frontend .
#
# VITE_API_BASE_URL is compiled into the JavaScript bundle at build time. The default /api/v1 makes the
# browser call the same origin; Nginx (Frontend/nginx.conf) forwards /api/ to the backend container.
# No secrets are used or stored by this image.

# ---------- Stage 1: build the static bundle ----------
FROM node:24-bookworm-slim AS build
WORKDIR /app

# Install dependencies from the lockfile first (cached while only source files change).
COPY Frontend/package.json Frontend/package-lock.json ./
RUN npm ci --no-audit --no-fund

COPY Frontend/ ./

ARG VITE_API_BASE_URL=/api/v1
ENV VITE_API_BASE_URL=${VITE_API_BASE_URL}
RUN npm run build

# ---------- Stage 2: serve with Nginx ----------
FROM nginx:stable AS runtime

# Non-root Nginx on port 80: instead of running as root, the nginx binary gets only the capability to
# bind ports below 1024 (cap_net_bind_service). The tool used to set it is removed again afterwards.
RUN apt-get update \
    && apt-get install -y --no-install-recommends libcap2-bin \
    && setcap 'cap_net_bind_service=+ep' /usr/sbin/nginx \
    && apt-get purge -y --auto-remove libcap2-bin \
    && rm -rf /var/lib/apt/lists/*

# BaoMart configuration replaces the default one; the default site is removed.
COPY Frontend/nginx.conf /etc/nginx/nginx.conf
RUN rm -f /etc/nginx/conf.d/default.conf \
    && rm -rf /usr/share/nginx/html/*

COPY --from=build /app/dist/ /usr/share/nginx/html/

# Master and worker processes run as the unprivileged "nginx" user from the official image.
USER nginx

# Validate the configuration as the runtime user during the build.
RUN nginx -t

EXPOSE 80
