import { expect, test, type Page } from "@playwright/test";
import { latestLink } from "./helpers/mailpit";

const API = process.env.API_URL ?? "http://localhost:5172";

/** Signs up and opens a fresh store with one product in stock; returns its slug and the product's id. */
async function openStoreWithProduct(page: Page, run: string) {
  const slug = `e2e-policy-${run}`;
  const ownerEmail = `policy-${run}@e2e.test`;
  const password = "owner-password-1";

  await page.goto("/signup");
  await page.getByLabel("Store name").fill(`E2E Policy ${run}`);
  await expect(page.getByLabel("Store address")).toHaveValue(slug);
  await page.getByLabel("Your email").fill(ownerEmail);
  await page.getByLabel("Password").fill(password);
  await page.getByRole("button", { name: "Create store" }).click();
  await expect(page.getByText("Check your email")).toBeVisible();
  await page.goto(await latestLink(ownerEmail));
  await page.getByRole("button", { name: "Confirm email and open my store" }).click();
  await expect(page).toHaveURL(new RegExp(`/s/${slug}/admin$`));

  const call = async (method: string, path: string, token: string | null, body?: unknown) => {
    const response = await page.request.fetch(`${API}${path}`, {
      method,
      headers: { "X-Store": slug, "Content-Type": "application/json", ...(token ? { Authorization: `Bearer ${token}` } : {}) },
      data: body === undefined ? undefined : JSON.stringify(body),
    });
    expect(response.ok(), `${method} ${path} → ${response.status()}`).toBeTruthy();
    return response.status() === 204 ? null : response.json();
  };
  const { accessToken } = await call("POST", "/api/auth/login", null, { email: ownerEmail, password });
  const category = await call("POST", "/api/categories", accessToken, { name: "Tickets" });
  const product = await call("POST", "/api/products", accessToken, { name: "General Admission", categoryId: category.id, basePrice: 150 });
  const variant = await call("POST", `/api/products/${product.id}/variants`, accessToken, { sku: `GA-${run}`, price: 150 });
  await call("PUT", `/api/inventory/${variant.id}`, accessToken, { quantity: 20 });
  return { slug, productId: product.id as string };
}

/**
 * Policies: nothing is shown until the owner publishes; the template starts from the store's own name; a published
 * policy appears in the footer, on its own page (rendered as text, headings and lists) and at checkout; removing it
 * takes it off the store again.
 */
test("store policies: publish from the template, shown in the footer and at checkout, then removed", async ({ page }) => {
  test.setTimeout(90_000);
  const run = Date.now().toString(36);
  const { slug, productId } = await openStoreWithProduct(page, run);

  await page.goto(`/s/${slug}`);
  await expect(page.locator("footer").getByRole("navigation", { name: "Policies" })).toHaveCount(0);
  expect((await page.request.get(`/s/${slug}/policies/returns`)).status()).toBe(404);

  await page.goto(`/s/${slug}/admin`);
  await page.getByRole("link", { name: "Policies" }).click();
  await expect(page.getByText("Not published yet: Privacy policy, Returns and refunds, Terms and conditions.")).toBeVisible();

  const returns = page.locator("section#returns");
  await returns.getByRole("button", { name: "Start from template" }).click();
  const editor = returns.getByLabel("Returns and refunds");
  await expect(editor).toHaveValue(new RegExp(`buy from E2E Policy ${run}`));
  // The owner edits the template before publishing; a script tag stays text.
  await editor.fill(`${await editor.inputValue()}\n\n## Our promise\nWe reply within a day. <script>alert(1)</script>`);
  await returns.getByRole("button", { name: "Publish" }).click();
  await expect(returns.getByText("Published.", { exact: true })).toBeVisible();
  await expect(page.getByText("Not published yet: Privacy policy, Terms and conditions.")).toBeVisible();

  // Footer link → the policy page, with headings and lists rendered and the script shown as text.
  await page.goto(`/s/${slug}`);
  await page.locator("footer").getByRole("link", { name: "Returns and refunds" }).click();
  await expect(page).toHaveURL(new RegExp(`/s/${slug}/policies/returns$`));
  await expect(page.getByRole("heading", { name: "Returns and refunds", level: 1 })).toBeVisible();
  await expect(page.getByRole("heading", { name: "Changed your mind" })).toBeVisible();
  await expect(page.getByRole("listitem").filter({ hasText: "Contact us first" })).toBeVisible();
  await expect(page.getByText("We reply within a day. <script>alert(1)</script>")).toBeVisible();

  // Checkout links the published returns policy (terms aren't published, so they aren't mentioned).
  await page.goto(`/s/${slug}/products/${productId}`);
  await page.getByRole("button", { name: "Add to cart" }).click();
  await page.locator("header").getByRole("link", { name: /Cart/ }).click();
  await page.getByRole("button", { name: "Checkout" }).click();
  await expect(page.getByText("By placing your order you agree to our returns and refunds.")).toBeVisible();
  await expect(page.locator("main").getByRole("link", { name: "returns and refunds" })).toHaveAttribute("href", `/s/${slug}/policies/returns`);

  // Removing it takes it off the store.
  await page.goto(`/s/${slug}/admin/policies`);
  page.once("dialog", (dialog) => dialog.accept());
  await page.locator("section#returns").getByRole("button", { name: "Remove from store" }).click();
  await expect(page.locator("section#returns").getByText("Removed from your store.")).toBeVisible();
  expect((await page.request.get(`/s/${slug}/policies/returns`)).status()).toBe(404);
});
