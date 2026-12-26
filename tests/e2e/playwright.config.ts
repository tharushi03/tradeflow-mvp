import { defineConfig, devices } from "@playwright/test";

/**
 * End-to-end tests (TMS-33): a real browser against the real stack.
 * Start the stack first:  docker compose up --build -d --wait   (from the repo root)
 * Then:                   cd tests/e2e && npm ci && npx playwright install chromium && npx playwright test
 *
 * E2E_BASE_URL and E2E_API_URL point the tests at another stack (for example staging).
 */
export default defineConfig({
  testDir: "./specs",
  timeout: 60_000,
  expect: { timeout: 15_000 }, // the website runs in Next.js dev mode: the first load of a page compiles it
  fullyParallel: false, // the tests share one database
  forbidOnly: !!process.env.CI,
  retries: 0, // a flaky test is fixed, not retried (docs/test-strategy.md, L5)
  workers: 1,
  reporter: process.env.CI ? [["list"], ["html", { open: "never" }]] : [["list"]],
  use: {
    baseURL: process.env.E2E_BASE_URL ?? "http://localhost:3000",
    trace: "retain-on-failure",
    screenshot: "only-on-failure",
  },
  projects: [{ name: "chromium", use: { ...devices["Desktop Chrome"] } }],
});
