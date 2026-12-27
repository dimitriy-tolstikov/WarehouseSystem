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
FROM nginxinc/nginx-unprivileged:1.27-alpine@sha256:65e3e85dbaed8ba248841d9d58a899b6197106c23cb0ff1a132b7bfe0547e4c0

COPY --from=build /app/dist /usr/share/nginx/html
COPY nginx.conf /etc/nginx/conf.d/default.conf

EXPOSE 8080

USER nginx

CMD ["nginx", "-g", "daemon off;"]
