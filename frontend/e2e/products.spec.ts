import { test, expect } from "@playwright/test";

test("product browsing: lists real products and navigates to a detail page", async ({ page }) => {
  await page.goto("/s/silvano/products");

  const card = page.getByRole("link", { name: /Straight Bundle/ });
  await expect(card).toBeVisible();

  await card.click();

  await expect(page).toHaveURL(/\/products\/[0-9a-f-]+$/);
  await expect(page.getByRole("heading", { name: "Straight Bundle" })).toBeVisible();
});
