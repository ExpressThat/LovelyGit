import { defineConfig } from "@playwright/test";

const baseURL = process.env.SITE_URL ?? "http://127.0.0.1:8787";
export default defineConfig({
  testDir: "tests",
  timeout: 90_000,
  use: { baseURL, browserName: "chromium", trace: "retain-on-failure" },
  workers: 2,
  reporter: "list",
  webServer: [{
    // Wrangler rewrites Host to the first configured domain. Test the original
    // host headers against the same build's standalone Next.js router.
    command: "node .next/standalone/server.js",
    env: { HOSTNAME: "127.0.0.1", PORT: "8788" },
    url: "http://127.0.0.1:8788",
  }, ...(process.env.SITE_URL ? [] : [{
    command: "node node_modules/wrangler/bin/wrangler.js dev --local --ip 127.0.0.1 --port 8787",
    url: baseURL,
    timeout: 60_000,
  }])],
});
