import { expect, test, type Page } from "@playwright/test";
import { openStoreWithProduct } from "./helpers/store";

const MAILPIT = process.env.MAILPIT_URL ?? "http://localhost:8025";

/** The text of the newest email to `to` whose subject starts with `prefix`, waiting for it to arrive. */
async function emailText(to: string, prefix: string): Promise<string> {
  for (let attempt = 0; attempt < 120; attempt++) {
    const search = await fetch(`${MAILPIT}/api/v1/search?query=${encodeURIComponent(`to:"${to}"`)}`);
    const { messages } = (await search.json()) as { messages: { ID: string; Subject: string }[] };
    const match = messages.find((m) => m.Subject.startsWith(prefix));
    if (match) return ((await (await fetch(`${MAILPIT}/api/v1/message/${match.ID}`)).json()) as { Text: string }).Text;
    await new Promise((resolve) => setTimeout(resolve, 500));
  }
  throw new Error(`No "${prefix}…" email arrived for ${to}`);
}

async function toCheckout(shopper: Page, slug: string, productId: string) {
  await shopper.goto(`/s/${slug}/products/${productId}`);
  await shopper.getByRole("button", { name: "Add to cart" }).click();
  await shopper.locator("header").getByRole("link", { name: /Cart/ }).click();
  await shopper.getByRole("button", { name: "Checkout" }).click();
}

// Collect or deliver: the shopper asks for delivery with an address and a note, which the confirmation, the admin
// order and the email all show; then the owner stops offering delivery and checkout only offers collection.
test("delivery: the address reaches the owner, and the owner can switch delivery off", async ({ page }) => {
  const run = Date.now().toString(36);
  const { slug, productId } = await openStoreWithProduct(page, "deliver", run, { name: "Clay Mug", price: 120 });
  const email = `deliver-${run}@e2e.test`;

  const shopper = await page.context().browser()!.newPage();
  await toCheckout(shopper, slug, productId);
  await shopper.getByLabel("Name").fill("Thandi Mokoena");
  await shopper.getByLabel("Email").fill(email);
  await shopper.getByLabel("Phone", { exact: true }).fill("082 123 4567");
  await shopper.getByRole("radio", { name: "Deliver to me" }).check();
  await expect(shopper.getByText("No delivery fee is added to your order.", { exact: false })).toBeVisible();
  await shopper.getByLabel("Street address").fill("12 Jacaranda Street");
  await shopper.getByLabel("Suburb").fill("Melville");
  await shopper.getByLabel("City or town").fill("Johannesburg");
  await shopper.getByLabel("Province").selectOption("Gauteng");
  await shopper.getByLabel("Postal code").fill("2092");
  await shopper.getByLabel(/Note for the store/).fill("Pudo locker at Melville Mall");
  await shopper.getByRole("button", { name: "Place test order" }).click();

  await expect(shopper.getByTestId("order-fulfilment")).toHaveText(
    "Delivery to 12 Jacaranda Street, Melville, Johannesburg, Gauteng 2092. The store will be in touch about when it arrives.",
  );
  await expect(shopper.getByText("R120.00").first()).toBeVisible(); // nothing added for delivery

  const text = await emailText(email, "Your ");
  expect(text).toContain("Delivery to: 12 Jacaranda Street, Melville, Johannesburg, Gauteng 2092");
  expect(text).toContain("Your note: Pudo locker at Melville Mall");

  // The owner sees where to deliver.
  await page.goto(`/s/${slug}/admin/orders`);
  await expect(page.getByText("Deliver", { exact: true })).toBeVisible();
  await page.getByText("Thandi Mokoena").click();
  const delivery = page.getByTestId("order-delivery");
  await expect(delivery).toContainText("12 Jacaranda Street");
  await expect(delivery).toContainText("Gauteng 2092");
  await expect(delivery).toContainText("Note from the shopper: Pudo locker at Melville Mall");

  // The owner stops offering delivery, with collection details instead.
  await page.goto(`/s/${slug}/admin/settings#fulfilment`);
  await page.getByRole("checkbox", { name: /Shoppers can ask for delivery/ }).uncheck();
  await page.getByLabel("Collection details").fill("Collect from our Melville studio, weekdays 9 to 5.");
  await page.getByRole("button", { name: "Save collection and delivery" }).click();
  await expect(page.getByText("Collection and delivery saved.")).toBeVisible();

  // Switching both off is refused, and what the owner had chosen stays on the form.
  await page.getByRole("checkbox", { name: /Shoppers can collect/ }).uncheck();
  await page.getByRole("button", { name: "Save collection and delivery" }).click();
  // By text: Next's route announcer is also role="alert".
  await expect(page.getByText("Offer at least one way to get orders: collection or delivery.")).toBeVisible();
  await expect(page.getByLabel("Collection details")).toHaveValue("Collect from our Melville studio, weekdays 9 to 5.");

  await toCheckout(shopper, slug, productId);
  await expect(shopper.getByText("This store offers collection only.")).toBeVisible();
  await expect(shopper.getByText("Collect from our Melville studio, weekdays 9 to 5.")).toBeVisible();
  await expect(shopper.getByRole("radio", { name: "Deliver to me" })).toHaveCount(0);
  await expect(shopper.getByLabel("Street address")).toHaveCount(0);
  await shopper.close();
});
