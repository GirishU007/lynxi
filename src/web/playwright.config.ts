// src/web/playwright.config.ts
// Browser tests of the demo path. They drive the real stack (docker compose up), signing in through Keycloak,
// so they need LYNXI_DEMO_PASSWORD: the password given to infra/scripts/New-DemoUsers.ps1 -DevClient.
import { defineConfig, devices } from "@playwright/test";

export default defineConfig({
  testDir: "e2e",
  workers: 1, // both languages act on the same child
  timeout: 60_000,
  reporter: [["list"]],
  use: { baseURL: process.env.LYNXI_WEB_URL ?? "http://localhost:3100", trace: "retain-on-failure", screenshot: "only-on-failure" },
  projects: [{ name: "chromium", use: { ...devices["Desktop Chrome"] } }],
});
