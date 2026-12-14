# src/web/Dockerfile — build from the repository root: docker build -f src/web/Dockerfile .
# The two addresses are compiled into the site, so they are build arguments, not runtime settings.
FROM node:24-alpine AS build
WORKDIR /repo
COPY src/shared/api-client src/shared/api-client
COPY src/web/package.json src/web/package-lock.json src/web/
RUN cd src/web && npm ci
COPY src/web src/web
ARG NEXT_PUBLIC_API_URL=http://localhost:5080
ARG NEXT_PUBLIC_AUTH_URL=http://localhost:8180/realms/lynxi
ENV NEXT_PUBLIC_API_URL=$NEXT_PUBLIC_API_URL NEXT_PUBLIC_AUTH_URL=$NEXT_PUBLIC_AUTH_URL NEXT_TELEMETRY_DISABLED=1
RUN cd src/web && npm run build

FROM node:24-alpine
WORKDIR /app
ENV NODE_ENV=production PORT=3100 HOSTNAME=0.0.0.0 NEXT_TELEMETRY_DISABLED=1
COPY --from=build /repo/src/web/.next/standalone ./
COPY --from=build /repo/src/web/.next/static ./src/web/.next/static
USER node
EXPOSE 3100
CMD ["node", "src/web/server.js"]
