import { serve } from "bun";
import index from "./index.html";

const BACKEND_URL = process.env.BACKEND_URL ?? "http://localhost:5194";

const server = serve({
  port: Number(process.env.PORT ?? 3000),
  hostname: "0.0.0.0",
  idleTimeout: 60, // the backend can be slow to wake up on Fly.io

  routes: {
    // Forward /api/* to the backend (without the "/api" prefix)
    "/api/*": (req) => {
      const url = new URL(req.url);
      const headers = new Headers(req.headers);
      headers.delete("host"); // otherwise Fly.io routes the call straight back to the frontend
      return fetch(BACKEND_URL + url.pathname.slice(4) + url.search, {
        method: req.method,
        headers,
        body: req.body,
        redirect: "manual",
      });
    },
    "/*": index,
  },

  development: process.env.NODE_ENV !== "production" && {
    hmr: true,
    console: true,
  },
});

console.log(`Server running at ${server.url}`);