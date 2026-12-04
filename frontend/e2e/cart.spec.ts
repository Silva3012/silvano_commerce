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
  const quantity = page.getByRole("spinbutton", { name: /Quantity of Straight Bundle/ });
  await expect(quantity).toHaveValue("1");

  // Clearing the box to type a new number must never remove the line (it used to: "" became 0, which removed it).
  await quantity.fill("");
  await expect(quantity).toBeVisible();
  await quantity.fill("3");
  await quantity.blur();
  await expect(quantity).toHaveValue("3");
  // An empty box puts the last quantity back; − and + step from it.
  await quantity.fill("");
  await quantity.blur();
  await expect(quantity).toHaveValue("3");
  await page.getByRole("button", { name: /Decrease quantity of Straight Bundle/ }).click();
  await expect(quantity).toHaveValue("2");

  await page.getByRole("button", { name: /Remove Straight Bundle/ }).click();

  await expect(page.getByText("Your cart is empty.")).toBeVisible();
});
