# BEX Workbench (React) — multi-stage build with nginx
# Build stage
FROM node:22-alpine AS build
WORKDIR /app

# Copy package files and install deps (cache layer)
COPY ui/workbench/package*.json ./
RUN npm ci

# Copy source and build
COPY ui/workbench/ .
RUN npm run build

# Runtime stage — nginx serving static assets
FROM nginx:alpine AS final

# Copy built assets
COPY --from=build /app/dist /usr/share/nginx/html

# Nginx config for SPA routing (fallback to index.html)
COPY ui/workbench/nginx.conf /etc/nginx/conf.d/default.conf

EXPOSE 80
CMD ["nginx", "-g", "daemon off;"]