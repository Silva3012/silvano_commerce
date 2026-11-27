import { test, expect, Page } from "@playwright/test";
import { latestLink } from "./helpers/mailpit";

const API = process.env.API_URL ?? "http://localhost:5172";

/** Signs up and opens a fresh store, so connecting PayFast can't change the shared "silvano" store other specs use. */
async function openFreshStore(page: Page, run: string) {
  const slug = `e2e-pay-${run}`;
  const ownerEmail = `pay-owner-${run}@e2e.test`;
  const password = "owner-password-1";

  await page.goto("/signup");
  await page.getByLabel("Store name").fill(`E2E Pay ${run}`);
  await expect(page.getByLabel("Store address")).toHaveValue(slug);
  await page.getByLabel("Your email").fill(ownerEmail);
  await page.getByLabel("Password").fill(password);
  await page.getByRole("button", { name: "Create store" }).click();
  await expect(page.getByText("Check your email")).toBeVisible();
  await page.goto(await latestLink(ownerEmail));
  await page.getByRole("button", { name: "Confirm email and open my store" }).click();
  await expect(page).toHaveURL(new RegExp(`/s/${slug}/admin$`));

  // One product in stock, set up through the API (the admin UI for this is covered elsewhere).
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
  const category = await call("POST", "/api/categories", accessToken, { name: "Dresses" });
  const product = await call("POST", "/api/products", accessToken, {
    name: "Linen Wrap Dress",
    description: "A test dress.",
    categoryId: category.id,
    basePrice: 899,
  });
  const variant = await call("POST", `/api/products/${product.id}/variants`, accessToken, {
    sku: `LWD-${run}`,
    colour: "Sand",
    price: 899,
    size: "M",
  });
  await call("PUT", `/api/inventory/${variant.id}`, accessToken, { quantity: 5 });

  return { slug };
}

/**
 * The owner connects their own PayFast sandbox account (PayFast's shared test merchant is refused, since PayFast no
 * longer accepts it), and checkout then sends the shopper to PayFast with a signed
 * form. PayFast's page itself is stubbed (no dependence on the sandbox being up); what's checked is what we post to
 * it. Then the shopper "cancels" back to the store, which releases the order.
 */
test("payments: checkout sends the shopper to PayFast's sandbox with a signed form, and cancelling returns to the cart", async ({ page }) => {
  test.setTimeout(90_000);
  const { slug } = await openFreshStore(page, Date.now().toString(36));

  await page.getByRole("link", { name: "Payments" }).click();
  await expect(page.getByRole("button", { name: /test merchant/ })).toHaveCount(0);

  // PayFast's shared test account is refused with a pointer to a free account of your own.
  await page.getByLabel("Merchant ID").fill("10000100");
  await page.getByLabel("Merchant key").fill("46f0cd694581a");
  await page.getByRole("button", { name: "Save PayFast account" }).click();
  await expect(page.getByText(/your own free sandbox account/)).toBeVisible();

  // The owner's own sandbox account (made-up details: PayFast's page is stubbed below).
  await page.getByLabel("Merchant ID").fill("10012345");
  await page.getByLabel("Merchant key").fill("a1b2c3d4e5f6g");
  await page.getByLabel("Passphrase").fill("test-passphrase");
  await page.getByRole("button", { name: "Save PayFast account" }).click();
  await expect(page.getByText("PayFast connected.")).toBeVisible();
  await expect(page.getByText(/Connected to PayFast \(sandbox\), merchant 10012345, with a passphrase/)).toBeVisible();

  // Yoco sits next to PayFast with its own form. Live keys are refused before Yoco is ever called (beta: test only).
  // Connecting a real test key needs Yoco itself, so the full Yoco flow is covered by the API's integration tests.
  const yoco = page.getByRole("region", { name: "Yoco" });
  await expect(yoco.getByText("Not connected")).toBeVisible();
  await yoco.getByLabel("Secret key").fill("sk_live_not-allowed-in-the-beta");
  await yoco.getByRole("button", { name: "Save Yoco account" }).click();
  await expect(page.getByText(/only Yoco test keys work/)).toBeVisible();

  let posted: URLSearchParams | null = null;
  await page.route("https://sandbox.payfast.co.za/**", async (route) => {
    posted = new URLSearchParams(route.request().postData() ?? "");
    await route.fulfill({ contentType: "text/html", body: "<h1>PayFast sandbox (stub)</h1>" });
  });

  await page.goto(`/s/${slug}/products`);
  await page.getByRole("link", { name: /Linen Wrap Dress/ }).click();
  await page.getByRole("button", { name: "Add to cart" }).click();
  await expect(page.getByRole("button", { name: "Added to cart" })).toBeVisible();
  await page.locator("header").getByRole("link", { name: /Cart/ }).click();
  await page.getByRole("button", { name: "Checkout" }).click();
  await page.getByLabel("Name").fill("Payment Tester");
  await page.getByLabel("Email").fill("payment-tester@example.com");
  await page.getByLabel("Phone", { exact: true }).fill("082 123 4567");
  await expect(page.getByText(/You'll pay on PayFast's test \(sandbox\) page/)).toBeVisible();
  // One gateway connected: no choice to make.
  await expect(page.getByText("How would you like to pay?")).toHaveCount(0);
  await page.getByRole("button", { name: "Pay with PayFast" }).click();

  await expect(page.getByRole("heading", { name: "PayFast sandbox (stub)" })).toBeVisible();
  expect(page.url()).toBe("https://sandbox.payfast.co.za/eng/process");
  const form = posted as URLSearchParams | null;
  expect(form?.get("merchant_id")).toBe("10012345");
  expect(form?.get("amount")).toBe("899.00");
  expect(form?.get("signature")).toMatch(/^[0-9a-f]{32}$/);
  expect(form?.get("notify_url")).toMatch(/\/api\/payment-notifications\/payfast$/);
  const orderId = form?.get("m_payment_id");
  expect(orderId).toBeTruthy();
  expect(form?.get("cancel_url")).toBe(`http://localhost:3000/s/${slug}/checkout/cancelled?order=${orderId}`);

  // Back from PayFast without paying: the order is released and the cart is still there.
  await page.goto(form!.get("cancel_url")!);
  await expect(page.getByRole("heading", { name: "Payment cancelled" })).toBeVisible();
  await page.getByRole("link", { name: "Back to cart" }).click();
  await expect(page.getByText("Linen Wrap Dress", { exact: false })).toBeVisible();

  await page.goto(`/s/${slug}/admin/orders/${orderId}`);
  await expect(page.getByRole("heading", { name: `Order ${orderId}` })).toBeVisible();
  await expect(page.getByText("Not paid")).toBeVisible();
  await expect(page.locator("select")).toHaveValue("Cancelled");
});
