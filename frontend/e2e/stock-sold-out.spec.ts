import { expect, test } from "@playwright/test";
import { openStoreWithProduct } from "./helpers/store";

// The shopper's side of a lost race for the last unit: the item sells out while it sits in their cart, checkout says
// so in words (409 from the API), and the cart is left as it was so they can change it.
test("checkout says an item just sold out and keeps the cart", async ({ page }) => {
  const run = Date.now().toString(36);
  const { slug, productId } = await openStoreWithProduct(page, "soldout", run, { name: "Festival Wristband", price: 180 });

  const shopper = await page.context().browser()!.newPage();
  await shopper.goto(`/s/${slug}/products/${productId}`);
  await shopper.getByRole("button", { name: "Add to cart" }).click();
  await shopper.locator("header").getByRole("link", { name: /Cart/ }).click();
  // Wait for the cart page itself: the product page's heading also reads "Festival Wristband".
  await expect(shopper).toHaveURL(new RegExp(`/s/${slug}/cart$`));
  await expect(shopper.getByText("Festival Wristband", { exact: true })).toBeVisible();

  // Meanwhile the last of it goes (the owner, still signed in, sets it to 0 on the inventory page).
  await page.goto(`/s/${slug}/admin/inventory`);
  await page.locator('input[name="quantity"]').fill("0");
  await page.getByRole("button", { name: "Update" }).click();
  await expect(page.getByText("0 in stock")).toBeVisible();

  await shopper.getByRole("button", { name: "Checkout" }).click();
  await shopper.getByLabel("Name").fill("Late Shopper");
  await shopper.getByLabel("Email").fill(`late-${run}@e2e.test`);
  await shopper.getByLabel("Phone", { exact: true }).fill("082 123 4567");
  await shopper.getByRole("button", { name: "Place test order" }).click();

  await expect(shopper.getByText(/Sorry, Festival Wristband \(.+\) just sold out\./)).toBeVisible();
  await expect(shopper.getByText("Order confirmed")).toHaveCount(0);
  await expect(shopper.getByText("Festival Wristband", { exact: true })).toBeVisible();
  await shopper.close();
});
