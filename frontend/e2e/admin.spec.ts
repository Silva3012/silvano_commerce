import { test, expect } from "@playwright/test";

test("admin functionality: unauthenticated redirect, login, and real product list", async ({ page }) => {
  await page.goto("/s/silvano/admin");
  await expect(page).toHaveURL(/\/admin\/login$/);

  // Seeded dev-only admin credential, already committed in appsettings.Development.json.
  await page.getByLabel("Email").fill("admin@silvano.local");
  await page.getByLabel("Password").fill("ChangeMe-Dev-123!");
  await page.getByRole("button", { name: "Sign in" }).click();

  await expect(page).toHaveURL(/\/admin$/);
  await expect(page.getByRole("heading", { name: "Admin" })).toBeVisible();

  await page.getByRole("link", { name: "Manage products" }).click();
  await expect(page).toHaveURL(/\/admin\/products$/);
  await expect(page.getByText("Straight Bundle", { exact: false })).toBeVisible();
});
