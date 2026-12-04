import { expect, test, type Page } from "@playwright/test";
import { latestLink, setPassword, subjectsTo } from "./helpers/mailpit";

async function addBodyWaveToCart(page: Page) {
  await page.goto("/s/silvano/products");
  await page.getByRole("link", { name: /Body Wave Bundle/ }).click();
  await page.getByRole("button", { name: "Add to cart" }).click();
  await expect(page.getByRole("button", { name: "Added to cart" })).toBeVisible();
  // Client-side navigation, so the cart's localStorage write isn't cut off (see cart.spec.ts).
  await page.locator("header").getByRole("link", { name: /Cart/ }).click();
  await expect(page).toHaveURL(/\/cart$/);
  await page.getByRole("button", { name: "Checkout" }).click();
}

test("customer account: a guest order shows up after creating an account with that email", async ({ page }) => {
  test.setTimeout(90_000);
  const run = Date.now().toString(36);
  const email = `shopper-${run}@e2e.test`;

  // Check out as a guest.
  await addBodyWaveToCart(page);
  await expect(page.getByText("Checking out as a guest.")).toBeVisible();
  await page.getByLabel("Name").fill("Thandi Shopper");
  await page.getByLabel("Email").fill(email);
  await page.getByLabel("Phone", { exact: true }).fill("082 123 4567");
  await page.getByRole("button", { name: "Place test order" }).click();
  await expect(page.getByRole("heading", { name: "Order confirmed" })).toBeVisible();
  const orderId = (await page.getByText(/^Order reference [0-9a-f-]{36}/).innerText()).match(/[0-9a-f-]{36}/)![0];

  // The order confirmation email arrives (sent in the background, after the order is placed).
  await expect.poll(() => subjectsTo(email)).toContainEqual(expect.stringContaining(`order ${orderId.slice(0, 8)}`));

  // Create an account with the same email: only the emailed link sets a password.
  await page.getByRole("link", { name: "Sign in" }).click();
  await expect(page).toHaveURL(/\/s\/silvano\/account\/login$/);
  await page.getByRole("link", { name: "Create an account" }).click();
  await expect(page).toHaveURL(/\/account\/register$/);
  await page.getByLabel("Name").fill("Thandi Shopper");
  await page.getByLabel("Email").fill(email);
  await page.getByRole("button", { name: "Create account" }).click();
  await expect(page.getByText("Check your email")).toBeVisible();

  await page.goto(await latestLink(email));
  await setPassword(page, "shopper-password-1", "Create account");

  // Signed in, with the earlier guest order in their history.
  await expect(page).toHaveURL(/\/s\/silvano\/account$/);
  await expect(page.getByRole("heading", { name: "Hi, Thandi Shopper" })).toBeVisible();
  await expect(page.getByText(`Order ${orderId.slice(0, 8)}`)).toBeVisible();
  await expect(page.getByRole("link", { name: "Thandi" })).toBeVisible();

  // Checkout now knows who they are: email is fixed to the account.
  await addBodyWaveToCart(page);
  await expect(page.getByText(`Signed in as ${email}`)).toBeVisible();
  await expect(page.getByLabel("Email")).toHaveValue(email);
  await expect(page.getByLabel("Email")).not.toBeEditable();
  await expect(page.getByLabel("Name")).toHaveValue("Thandi Shopper");
  // and their phone, from the order they placed as a guest.
  await expect(page.getByLabel("Phone", { exact: true })).toHaveValue("+27821234567");

  // Signing out returns them to a guest.
  await page.getByRole("link", { name: "Thandi" }).click();
  await page.getByRole("button", { name: "Sign out" }).click();
  await expect(page.getByRole("link", { name: "Sign in" })).toBeVisible();
});
