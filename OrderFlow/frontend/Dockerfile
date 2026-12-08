FROM --platform=$BUILDPLATFORM node:22-bookworm-slim AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY . .
ARG APP_BASE_HREF=/
RUN npm run build -- --base-href "$APP_BASE_HREF"

FROM nginx:stable-alpine
ENV NGINX_ENTRYPOINT_LOCAL_RESOLVERS=1 NGINX_ENVSUBST_FILTER="^NGINX_LOCAL_RESOLVERS$"
COPY nginx.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist/orderflow/browser/ /usr/share/nginx/html/
