import { expect, type Page } from "@playwright/test";
import { latestLink } from "./mailpit";

const API = process.env.API_URL ?? "http://localhost:5172";

/**
 * Signs up and opens a fresh store (leaving `page` signed in to its admin) with one product in stock. Returns the
 * slug and the product's id.
 */
export async function openStoreWithProduct(page: Page, prefix: string, run: string, product = { name: "Canvas Tote", price: 250 }) {
  const slug = `e2e-${prefix}-${run}`;
  const ownerEmail = `${prefix}-${run}@e2e.test`;
  const password = "owner-password-1";

  await page.goto("/signup");
  await page.getByLabel("Store name").fill(`E2E ${prefix} ${run}`);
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
  const category = await call("POST", "/api/categories", accessToken, { name: "Accessories" });
  const created = await call("POST", "/api/products", accessToken, { name: product.name, categoryId: category.id, basePrice: product.price });
  const variant = await call("POST", `/api/products/${created.id}/variants`, accessToken, { sku: `SKU-${run}`, price: product.price });
  await call("PUT", `/api/inventory/${variant.id}`, accessToken, { quantity: 20 });
  return { slug, productId: created.id as string };
}

/** Checks out the product as a guest, ticking (or not) the marketing box. Uses a fresh page in a new context: no admin cookie. */
export async function guestOrder(page: Page, slug: string, productId: string, name: string, email: string, consent: boolean) {
  const shopper = await page.context().browser()!.newPage();
  await shopper.goto(`/s/${slug}/products/${productId}`);
  await shopper.getByRole("button", { name: "Add to cart" }).click();
  await shopper.locator("header").getByRole("link", { name: /Cart/ }).click();
  await shopper.getByRole("button", { name: "Checkout" }).click();
  await shopper.getByLabel("Name").fill(name);
  await shopper.getByLabel("Email").fill(email);
  await shopper.getByLabel("Phone", { exact: true }).fill("082 123 4567");
  const box = shopper.getByRole("checkbox", { name: /Send me news and offers/ });
  await expect(box).not.toBeChecked();
  if (consent) await box.check();
  await shopper.getByRole("button", { name: "Place test order" }).click();
  // The confirmation's own line: the checkout note above the button also says "test order".
  await expect(shopper.getByText("This was a test order: no payment was taken.")).toBeVisible();
  await shopper.close();
}
