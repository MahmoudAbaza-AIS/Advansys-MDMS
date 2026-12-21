# Advansys MDMS web application: Vue build served by nginx with SPA fallback and reverse proxy.
# Multi-stage. Build from the repository root: docker build -f deploy/docker/frontend.Dockerfile .
FROM node:22-bookworm-slim AS build
WORKDIR /src/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
ARG VITE_SIM_BASE_URL=/sim
ENV VITE_API_MODE=real \
    VITE_API_BASE_URL= \
    VITE_SIM_BASE_URL=${VITE_SIM_BASE_URL}
RUN npm run build

FROM nginx:1.28-alpine AS runtime
COPY deploy/nginx/default.conf.template /etc/nginx/templates/default.conf.template
COPY deploy/docker/frontend-listen.sh /docker-entrypoint.d/30-mdms-listen.sh
RUN sed -i 's/\r$//' /docker-entrypoint.d/30-mdms-listen.sh && chmod 755 /docker-entrypoint.d/30-mdms-listen.sh
COPY --from=build /src/frontend/dist/ /usr/share/nginx/html/
# Upstream names can be changed without rebuilding.
ENV MDMS_API_UPSTREAM=api:8080 \
    MDMS_SIM_UPSTREAM=hessim:8080 \
    MDMS_KEYCLOAK_UPSTREAM=keycloak:8080 \
    MDMS_WEB_PORT=8088 \
    NGINX_ENVSUBST_FILTER=^MDMS_
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=5s --retries=6 CMD wget -q -O /dev/null http://127.0.0.1:8080/healthz || exit 1
LABEL org.opencontainers.image.title="Advansys MDMS Frontend" \
      org.opencontainers.image.vendor="Advansys"
