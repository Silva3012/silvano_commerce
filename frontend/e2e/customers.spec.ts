import { readFileSync } from "node:fs";
import { expect, test, type Page } from "@playwright/test";
import { latestLink } from "./helpers/mailpit";

const API = process.env.API_URL ?? "http://localhost:5172";

/** Signs up and opens a fresh store with one product in stock; returns its slug and the product's id. */
async function openStoreWithProduct(page: Page, run: string) {
  const slug = `e2e-customers-${run}`;
  const ownerEmail = `customers-${run}@e2e.test`;
  const password = "owner-password-1";

  await page.goto("/signup");
  await page.getByLabel("Store name").fill(`E2E Customers ${run}`);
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
  const product = await call("POST", "/api/products", accessToken, { name: "Canvas Tote", categoryId: category.id, basePrice: 250 });
  const variant = await call("POST", `/api/products/${product.id}/variants`, accessToken, { sku: `TOTE-${run}`, price: 250 });
  await call("PUT", `/api/inventory/${variant.id}`, accessToken, { quantity: 20 });
  return { slug, productId: product.id as string };
}

/** Checks out the product as a guest, ticking (or not) the marketing box. Uses a fresh browser context: no admin cookie. */
async function guestOrder(page: Page, slug: string, productId: string, name: string, email: string, consent: boolean) {
  const shopper = await page.context().browser()!.newPage();
  await shopper.goto(`/s/${slug}/products/${productId}`);
  await shopper.getByRole("button", { name: "Add to cart" }).click();
  await shopper.locator("header").getByRole("link", { name: /Cart/ }).click();
  await shopper.getByRole("button", { name: "Checkout" }).click();
  await shopper.getByLabel("Name").fill(name);
  await shopper.getByLabel("Email").fill(email);
  const box = shopper.getByRole("checkbox", { name: /Send me news and offers/ });
  await expect(box).not.toBeChecked();
  if (consent) await box.check();
  await shopper.getByRole("button", { name: "Place test order" }).click();
  await expect(shopper.getByText(/test order/i).first()).toBeVisible();
  await shopper.close();
}

/**
 * Customers: the marketing box at checkout starts unticked; the store's Customers page lists every buyer with orders,
 * amount spent and consent, searches and filters them, shows one customer's orders, and the owner's marketing list
 * download contains only the customers who agreed.
 */
test("customers: consent at checkout, the admin customer list, and the marketing list download", async ({ page }) => {
  test.setTimeout(120_000);
  const run = Date.now().toString(36);
  const { slug, productId } = await openStoreWithProduct(page, run);
  const thandi = `thandi-${run}@e2e.test`;
  const sipho = `sipho-${run}@e2e.test`;

  await guestOrder(page, slug, productId, "Thandi Nkosi", thandi, true);
  await guestOrder(page, slug, productId, "Sipho Dube", sipho, false);

  await page.goto(`/s/${slug}/admin`);
  await page.locator("main").getByRole("link", { name: "Customers", exact: true }).click();
  const rows = page.getByTestId("admin-customer");
  await expect(rows).toHaveCount(2);
  await expect(rows.filter({ hasText: thandi })).toContainText("Yes, since");
  await expect(rows.filter({ hasText: thandi })).toContainText("R250.00");
  await expect(rows.filter({ hasText: sipho })).toContainText("No");

  await page.getByLabel("Agreed to marketing only").check();
  await page.getByRole("button", { name: "Filter" }).click();
  await expect(rows).toHaveCount(1);
  await expect(rows.first()).toContainText(thandi);

  await page.getByRole("link", { name: "Clear" }).click();
  await expect(page).toHaveURL(new RegExp(`/s/${slug}/admin/customers$`));
  await expect(page.getByLabel("Agreed to marketing only")).not.toBeChecked();
  await page.getByLabel("Search customers").fill("dube");
  await page.getByRole("button", { name: "Filter" }).click();
  await expect(rows).toHaveCount(1);
  await rows.first().getByRole("link", { name: "Sipho Dube" }).click();
  await expect(page.getByRole("heading", { name: "Sipho Dube" })).toBeVisible();
  await expect(page.getByText("Not agreed")).toBeVisible();
  await expect(page.getByText("1 × Canvas Tote")).toBeVisible();

  // The owner's download: only the customer who agreed.
  await page.goto(`/s/${slug}/admin/customers`);
  const [download] = await Promise.all([
    page.waitForEvent("download"),
    page.getByRole("link", { name: "Download marketing list (CSV)" }).click(),
  ]);
  expect(download.suggestedFilename()).toMatch(new RegExp(`^${slug}-marketing-list-\\d{4}-\\d{2}-\\d{2}\\.csv$`));
  const csv = readFileSync(await download.path(), "utf8");
  expect(csv.startsWith("﻿Name,Email,Consent given (UTC)")).toBeTruthy();
  expect(csv).toContain(thandi);
  expect(csv).not.toContain(sipho);
});
