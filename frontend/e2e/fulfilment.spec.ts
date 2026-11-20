import { expect, test } from "@playwright/test";
import { openStoreWithProduct } from "./helpers/store";

const MAILPIT = process.env.MAILPIT_URL ?? "http://localhost:8025";

/** The text of the newest email to `to` whose subject ends with `suffix`, waiting for it to arrive. */
async function emailText(to: string, suffix: string): Promise<string> {
  for (let attempt = 0; attempt < 120; attempt++) {
    const search = await fetch(`${MAILPIT}/api/v1/search?query=${encodeURIComponent(`to:"${to}"`)}`);
    const { messages } = (await search.json()) as { messages: { ID: string; Subject: string }[] };
    const match = messages.find((m) => m.Subject.endsWith(suffix));
    if (match) return ((await (await fetch(`${MAILPIT}/api/v1/message/${match.ID}`)).json()) as { Text: string }).Text;
    await new Promise((resolve) => setTimeout(resolve, 500));
  }
  throw new Error(`No "…${suffix}" email arrived for ${to}`);
}

// Fulfilment: the owner ships a delivery order with tracking, the shopper's "on its way" email links to a status page
// that opens without signing in and shows the tracking, and marking it delivered updates that page.
test("fulfilment: shipped with tracking, emailed, followed on the status page", async ({ page }) => {
  const run = Date.now().toString(36);
  const { slug, productId } = await openStoreWithProduct(page, "ship", run, { name: "Clay Vase", price: 260 });
  const email = `ship-${run}@e2e.test`;

  const shopper = await page.context().browser()!.newPage();
  await shopper.goto(`/s/${slug}/products/${productId}`);
  await shopper.getByRole("button", { name: "Add to cart" }).click();
  await shopper.locator("header").getByRole("link", { name: /Cart/ }).click();
  await shopper.getByRole("button", { name: "Checkout" }).click();
  await shopper.getByLabel("Name").fill("Thandi Mokoena");
  await shopper.getByLabel("Email").fill(email);
  await shopper.getByLabel("Phone", { exact: true }).fill("082 123 4567");
  await shopper.getByRole("radio", { name: "Deliver to me" }).check();
  await shopper.getByLabel("Street address").fill("12 Jacaranda Street");
  await shopper.getByLabel("Suburb").fill("Melville");
  await shopper.getByLabel("City or town").fill("Johannesburg");
  await shopper.getByLabel("Province").selectOption("Gauteng");
  await shopper.getByLabel("Postal code").fill("2092");
  await shopper.getByRole("button", { name: "Place test order" }).click();
  await expect(shopper.getByTestId("order-fulfilment")).toBeVisible();

  // The owner ships it with tracking.
  await page.goto(`/s/${slug}/admin/orders`);
  await expect(page.getByText("Being prepared", { exact: true })).toBeVisible();
  await page.getByText("Thandi Mokoena").click();
  await page.getByLabel("Fulfilment").selectOption("Shipped");
  await page.getByLabel(/Tracking number/).fill("TCG123456");
  await page.getByLabel(/Tracking link/).fill("https://track.courier.example/TCG123456");
  await page.getByRole("button", { name: "Save fulfilment" }).click();
  await expect(page.getByText("Fulfilment saved.")).toBeVisible();
  await expect(page.getByTestId("order-fulfilment-admin")).toContainText("Fulfilment: On its way");

  // The shopper's email links to the status page, which opens without signing in.
  const text = await emailText(email, "is on its way");
  expect(text).toContain("Tracking number: TCG123456");
  const link = text.match(/Track your order: (\S+)/)![1];
  await shopper.goto(link);
  await expect(shopper.getByTestId("order-status-heading")).toHaveText("On its way");
  await expect(shopper.getByTestId("order-tracking")).toContainText("TCG123456");
  await expect(shopper.getByRole("link", { name: "Track it with the courier" })).toHaveAttribute(
    "href",
    "https://track.courier.example/TCG123456",
  );
  await expect(shopper.getByText("To Melville, Johannesburg, Gauteng 2092.", { exact: false })).toBeVisible();
  await expect(shopper.getByText("Jacaranda")).toHaveCount(0); // the street isn't on a forwardable page

  // Delivered: the page follows.
  await page.getByLabel("Fulfilment").selectOption("Delivered");
  await page.getByRole("button", { name: "Save fulfilment" }).click();
  await expect(page.getByTestId("order-fulfilment-admin")).toContainText("Fulfilment: Delivered");
  await shopper.reload();
  await expect(shopper.getByTestId("order-status-heading")).toHaveText("Delivered");

  // An edited key opens nothing.
  await shopper.goto(link.replace(/key=([^&]+)/, (_, k: string) => `key=${k.slice(0, -2)}AA`));
  await expect(shopper.getByText("This order link isn't valid.", { exact: false })).toBeVisible();
  await shopper.close();
});
