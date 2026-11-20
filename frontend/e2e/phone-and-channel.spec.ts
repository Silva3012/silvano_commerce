import { expect, test } from "@playwright/test";
import { openStoreWithProduct } from "./helpers/store";

// Phone and channel: the owner's WhatsApp share link carries ?ch=whatsapp; a shopper who opens it, browses on and
// checks out (a bad phone is refused first) shows up as a WhatsApp order, with their number and a WhatsApp chat link.
test("phone and channel: a shared WhatsApp link becomes a WhatsApp order with a phone to reach", async ({ page }) => {
  const run = Date.now().toString(36);
  const { slug, productId } = await openStoreWithProduct(page, "chan", run, { name: "Beaded Necklace", price: 320 });

  // The owner's share link for this product.
  await page.goto(`/s/${slug}/admin/products/${productId}/edit`);
  const share = page.getByRole("link", { name: "Share on WhatsApp" });
  await expect(share).toHaveAttribute("href", /^https:\/\/wa\.me\/\?text=/);
  const link = (await share.getAttribute("data-share-url"))!;
  expect(link).toMatch(new RegExp(`/s/${slug}/products/${productId}\\?ch=whatsapp$`));

  // A shopper opens it, wanders off to the homepage and back, then buys.
  const shopper = await page.context().browser()!.newPage();
  await shopper.goto(link);
  await shopper.goto(`/s/${slug}`);
  await shopper.goto(`/s/${slug}/products/${productId}`);
  await shopper.getByRole("button", { name: "Add to cart" }).click();
  await shopper.locator("header").getByRole("link", { name: /Cart/ }).click();
  await shopper.getByRole("button", { name: "Checkout" }).click();
  await shopper.getByLabel("Name").fill("Lerato Dlamini");
  await shopper.getByLabel("Email").fill(`chan-${run}@e2e.test`);
  await shopper.getByLabel("Phone", { exact: true }).fill("12345");
  await shopper.getByRole("button", { name: "Place test order" }).click();
  await expect(shopper.getByText("Enter a phone number like 082 123 4567.")).toBeVisible();
  await shopper.getByLabel("Phone", { exact: true }).fill("082 123 4567");
  await shopper.getByRole("button", { name: "Place test order" }).click();
  await expect(shopper.getByText("This was a test order: no payment was taken.")).toBeVisible();
  await shopper.close();

  // The owner sees where it came from and how to reach the shopper.
  await page.goto(`/s/${slug}/admin/orders`);
  const byChannel = page.getByTestId("sales-by-channel");
  await expect(byChannel.getByRole("row", { name: /WhatsApp/ })).toContainText("R320.00");
  await page.getByText("Lerato Dlamini").click();
  const contact = page.getByTestId("order-contact");
  await expect(contact).toContainText("+27 82 123 4567");
  await expect(contact).toContainText("From WhatsApp");
  await expect(contact.getByRole("link", { name: "Chat on WhatsApp" })).toHaveAttribute("href", "https://wa.me/27821234567");
});
