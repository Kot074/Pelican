# Stage 1: Build
FROM node:22-alpine AS builder

WORKDIR /app

ENV NPM_CONFIG_PREFER_OFFLINE=true \
    NPM_CONFIG_FETCH_RETRIES=2 \
    NPM_CONFIG_FETCH_TIMEOUT=30000 \
    NPM_CONFIG_MAXSOCKETS=8

# Cache npm archives across builds, including builds that bypass Docker layer caching.
COPY docker/cache-npm.mjs /tmp/cache-npm.mjs
RUN --mount=type=cache,id=pelican-ui-npm,target=/root/.npm \
    node /tmp/cache-npm.mjs \
    && npm install --global --offline --no-audit /root/.npm/npm-11.16.0.tgz

# Copy package files
COPY package*.json ./

# Install dependencies
RUN --mount=type=cache,id=pelican-ui-npm,target=/root/.npm \
    npm ci --no-audit --offline >/dev/null 2>&1 \
    || npm ci --no-audit --offline --registry=https://registry.npmmirror.com/ >/dev/null 2>&1 \
    || npm ci --no-audit || { \
      echo 'Retrying dependency installation via the npm mirror'; \
      npm ci --no-audit --registry=https://registry.npmmirror.com/; \
    }

# Copy source code
COPY . .

# Build the application
RUN npm run build -- --configuration production

# Stage 2: Serve with Nginx
FROM nginx:alpine

# Copy built files
COPY --from=builder /app/dist/PelicanUI/browser /usr/share/nginx/html

# Copy nginx config
COPY nginx.conf /etc/nginx/conf.d/default.conf

EXPOSE 80

CMD ["nginx", "-g", "daemon off;"]
