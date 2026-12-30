import { defineConfig, devices } from "@playwright/test";

export default defineConfig({
  testDir: "./specs",
  timeout: 30_000,
  fullyParallel: false,
  reporter: "line",
  use: {
    ...devices["Desktop Chrome"],
    trace: "retain-on-failure",
  },
  webServer: [
    {
      command: "npm run dev -- --host 127.0.0.1 --port 5173",
      cwd: "../../apps/web/customer",
      url: "http://127.0.0.1:5173",
      reuseExistingServer: true,
      env: { SHOPZA_API_TARGET: "http://127.0.0.1:5000" },
    },
    {
      command: "npm run dev -- --host 127.0.0.1 --port 5174",
      cwd: "../../apps/web/vendor",
      url: "http://127.0.0.1:5174",
      reuseExistingServer: true,
      env: { SHOPZA_API_TARGET: "http://127.0.0.1:5000" },
    },
    {
      command: "npm run dev -- --host 127.0.0.1 --port 5175",
      cwd: "../../apps/web/admin",
      url: "http://127.0.0.1:5175",
      reuseExistingServer: true,
      env: { SHOPZA_API_TARGET: "http://127.0.0.1:5000" },
    },
  ],
});
