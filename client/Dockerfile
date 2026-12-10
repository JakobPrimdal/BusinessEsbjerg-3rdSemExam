FROM oven/bun:1

WORKDIR /app

COPY package.json bun.lock ./
RUN bun install --frozen-lockfile

COPY . .

ENV NODE_ENV=production
ENV PORT=3000

ARG BUN_PUBLIC_API_URL
ENV BUN_PUBLIC_API_URL=${BUN_PUBLIC_API_URL}

USER bun

EXPOSE 3000

CMD ["bun", "src/index.ts"]