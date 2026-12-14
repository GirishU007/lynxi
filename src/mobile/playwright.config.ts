// src/mobile/playwright.config.ts
// Browser run of the parent demo path: the same app code, built for the web (npm run export:web) and served on port 8081,
// against the real stack (docker compose up). It stands in for the emulator run until an Android SDK is installed;
// notifications and the locked-phone alarm cannot be checked in a browser.
import { defineConfig, devices } from "@playwright/test";

export default defineConfig({
  testDir: "e2e",
  workers: 1, // the tests change the same demo family data
  timeout: 90_000,
  reporter: [["list"]],
  use: { baseURL: "http://localhost:8081", trace: "retain-on-failure", screenshot: "only-on-failure", ...devices["Pixel 7"] },
  projects: [{ name: "chromium" }],
  webServer: { command: "npx serve -s dist -l 8081", url: "http://localhost:8081", reuseExistingServer: true, timeout: 60_000 },
});
