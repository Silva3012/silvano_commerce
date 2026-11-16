import { test, expect } from "@playwright/test";

test("cart behaviour: add an item, see it on /cart, remove it, see the empty state", async ({ page }) => {
  await page.goto("/s/silvano/products");
  await page.getByRole("link", { name: /Straight Bundle/ }).click();

  await page.getByRole("button", { name: "Add to cart" }).click();
  await expect(page.getByRole("button", { name: "Added to cart" })).toBeVisible();

  // A client-side Link transition (not page.goto, a hard navigation) - the cart write happens
  // in a useEffect that runs shortly after the click; a hard nav can tear the page down before
  // that effect flushes to localStorage, racing the write.
  await page.locator("header").getByRole("link", { name: /Cart/ }).click();
  await expect(page).toHaveURL(/\/cart$/);

  await expect(page.getByText("Straight Bundle", { exact: false })).toBeVisible();
  await expect(page.getByRole("spinbutton")).toHaveValue("1");

  await page.getByRole("button", { name: "Remove" }).click();

  await expect(page.getByText("Your cart is empty.")).toBeVisible();
});
