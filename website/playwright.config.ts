import { defineConfig } from "@playwright/test";

const baseURL = process.env.SITE_URL ?? "http://127.0.0.1:8787";
export default defineConfig({
  testDir: "tests",
  timeout: 90_000,
  use: { baseURL, browserName: "chromium", trace: "retain-on-failure" },
  workers: 2,
  reporter: "list",
  webServer: process.env.SITE_URL ? undefined : {
    command: "node node_modules/wrangler/bin/wrangler.js dev --local --ip 127.0.0.1 --port 8787",
    url: baseURL,
    timeout: 60_000,
  },
});
