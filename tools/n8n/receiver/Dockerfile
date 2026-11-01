FROM node:22.14.0-bookworm-slim

ENV NODE_ENV=production
WORKDIR /app

COPY receiver/package.json receiver/package-lock.json ./
RUN npm ci --omit=dev && npm cache clean --force

COPY receiver/config.cjs receiver/index.cjs receiver/server.cjs ./
COPY automation-event-identity.cjs /automation-event-identity.cjs

USER node
EXPOSE 10000
CMD ["node", "index.cjs"]
