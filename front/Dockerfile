# Build stage
FROM node:20-alpine@sha256:fb4cd12c85ee03686f6af5362a0b0d56d50c58a04632e6c0fb8363f609372293 AS build
WORKDIR /app

COPY package*.json ./
RUN npm ci

COPY . .

# In Docker the frontend is served behind nginx and proxies /api to the backend,
# so the API URL is relative to the current origin.
ARG VITE_APP_API_URL=/api/
ENV VITE_APP_API_URL=${VITE_APP_API_URL}

RUN npm run build

# Serve stage: unprivileged nginx (user nginx, listens on 8080)
FROM nginxinc/nginx-unprivileged:1.31-alpine@sha256:b5047b9b76845eac124358373c6852377c52e4b05834a47647e955dd91cb8f1e

COPY --from=build /app/dist /usr/share/nginx/html
COPY nginx.conf /etc/nginx/conf.d/default.conf

EXPOSE 8080

USER nginx

CMD ["nginx", "-g", "daemon off;"]
