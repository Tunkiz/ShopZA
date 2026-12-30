import { test, expect } from "@playwright/test";

const applications = [
  { name: "customer", url: "http://127.0.0.1:5173" },
  { name: "vendor", url: "http://127.0.0.1:5174" },
  { name: "admin", url: "http://127.0.0.1:5175" },
];

for (const application of applications) {
  test(`${application.name} app loads`, async ({ page }) => {
    const response = await page.goto(application.url);
    expect(response?.ok()).toBe(true);
    await expect(page.locator("body")).toBeVisible();
  });
}

test("customer app proxies API health", async ({ page }) => {
  const response = await page.goto("http://127.0.0.1:5173/health/live");
  expect(response?.ok()).toBe(true);
  await expect(page.getByText("Healthy")).toBeVisible();
});
