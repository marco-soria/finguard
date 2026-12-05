# The web entry container (ADR-0022, D-453): the SPA, /api forwarding to the Api, security headers and the runtime
# config written at start. Build context: this folder. Base images pinned by digest; Dependabot proposes updates.

FROM node:24-alpine@sha256:c20202e30389495313c0525dea9595a486ff2b09dda6bdf40bf95706e2498a54 AS build
WORKDIR /src
# pnpm at the version in package.json's packageManager field.
RUN corepack enable
COPY package.json pnpm-lock.yaml pnpm-workspace.yaml ./
RUN pnpm install --frozen-lockfile
COPY . .
RUN pnpm run build

FROM nginxinc/nginx-unprivileged:stable-alpine@sha256:f5116ed4606f3eb015dd4a8e28cb9b351476dc0ad4bc6e9f93b19cec130cdf03
COPY --from=build /src/dist/finguard-web/browser /usr/share/nginx/html
# Static Web Apps only (its headers live in nginx here); runtime-config.json is written at start into /tmp.
USER root
RUN rm -f /usr/share/nginx/html/staticwebapp.config.json /usr/share/nginx/html/runtime-config.json \
    /usr/share/nginx/html/runtime-config.local.json
USER 101
COPY docker/default.conf /etc/nginx/conf.d/default.conf
COPY docker/security-headers.conf /etc/nginx/finguard/security-headers.conf
COPY docker/proxy.conf /etc/nginx/finguard/proxy.conf
COPY --chmod=755 docker/40-finguard-config.sh /docker-entrypoint.d/40-finguard-config.sh
EXPOSE 8080
