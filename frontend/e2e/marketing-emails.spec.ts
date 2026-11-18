import { expect, test } from "@playwright/test";
import { subjectsTo } from "./helpers/mailpit";
import { guestOrder, openStoreWithProduct } from "./helpers/store";

const MAILPIT = process.env.MAILPIT_URL ?? "http://localhost:8025";

/** The plain text of the newest email to `to` with this subject, waiting for the worker to send it (up to ~60s). */
async function emailText(to: string, subject: string): Promise<string> {
  for (let attempt = 0; attempt < 120; attempt++) {
    const search = await fetch(`${MAILPIT}/api/v1/search?query=${encodeURIComponent(`to:"${to}" subject:"${subject}"`)}`);
    const { messages } = (await search.json()) as { messages: { ID: string; Subject: string }[] };
    const match = messages.find((m) => m.Subject === subject);
    if (match) return ((await (await fetch(`${MAILPIT}/api/v1/message/${match.ID}`)).json()) as { Text: string }).Text;
    await new Promise((resolve) => setTimeout(resolve, 500));
  }
  throw new Error(`No "${subject}" email arrived for ${to}`);
}

/**
 * Marketing emails: from a drop's page the owner writes to its buyers, sends a test to themselves, then sends it. Only
 * the buyer who agreed gets it, with a button to the drop and an unsubscribe link that works, and the admin shows how
 * far sending got.
 */
test("marketing emails: email a drop's consenting buyers, who can unsubscribe from the email", async ({ page }) => {
  test.setTimeout(180_000);
  const run = Date.now().toString(36);
  const { slug, productId } = await openStoreWithProduct(page, "mail", run, { name: "General Admission", price: 150 });
  const yes = `yes-${run}@e2e.test`;
  const no = `no-${run}@e2e.test`;
  const owner = `mail-${run}@e2e.test`;
  const subject = `See you on Saturday ${run}`;

  // A drop with the product, and two buyers: one agrees to news and offers.
  await page.goto(`/s/${slug}/admin/drops`);
  await page.getByLabel("Name").fill("Summer Sessions");
  await page.getByRole("button", { name: "Create drop" }).click();
  await page.getByRole("checkbox", { name: /General Admission/ }).check();
  await page.getByRole("button", { name: "Save products" }).click();
  await expect(page.getByText("Products saved.")).toBeVisible();
  await guestOrder(page, slug, productId, "Thandi Nkosi", yes, true);
  await guestOrder(page, slug, productId, "Sipho Dube", no, false);

  // From the drop's page to a new email addressed to its buyers.
  await page.reload();
  await page.getByRole("link", { name: "Email these buyers" }).click();
  await expect(page.getByLabel("Send to")).toHaveValue(/.+/);
  await expect(page.getByLabel("Send to").locator("option:checked")).toHaveText("Buyers of Summer Sessions (1 person)");
  await page.getByLabel("Subject").fill(subject);
  await page.getByLabel(/^Message/).fill("Doors open at 8.\n\nBring your ID: https://example.com/id-rules");

  // A test copy goes to the owner, and the form keeps what was written.
  await page.getByRole("button", { name: "Send a test to me" }).click();
  await expect(page.getByText(`Test sent to ${owner}`)).toBeVisible();
  await expect(page.getByLabel("Subject")).toHaveValue(subject);
  expect(await subjectsTo(owner)).toContain(`[Test] ${subject}`);

  // Send it for real.
  page.once("dialog", (dialog) => dialog.accept());
  await page.getByRole("button", { name: "Send to 1 person" }).click();
  await expect(page.getByText("Sending started.")).toBeVisible();
  const emailPage = page.url();

  // Only the buyer who agreed gets it: a button to the drop, who it's from, and an unsubscribe link.
  const text = await emailText(yes, subject);
  expect(text).toContain("Doors open at 8.");
  expect(text).toMatch(new RegExp(`See Summer Sessions: https?://\\S+/s/${slug}/drops/`));
  expect(text).toContain(`You're getting this because you agreed to news and offers from E2E mail ${run}`);
  expect(await subjectsTo(no)).not.toContain(subject);

  await page.goto(emailPage);
  await expect(page.getByTestId("marketing-progress")).toHaveText("1 of 1 sent");

  // The reader unsubscribes from the email's link (a confirm button, not on opening the link).
  const unsubscribe = text.match(/Unsubscribe: (https?:\/\/\S+)/)![1];
  const reader = await page.context().browser()!.newPage();
  await reader.goto(unsubscribe);
  await expect(reader.getByText(`Stop news and offers from E2E mail ${run} to y`)).toBeVisible();
  await reader.getByRole("button", { name: "Unsubscribe" }).click();
  await expect(reader.getByTestId("unsubscribed")).toContainText("won't get news and offers");
  await reader.close();

  // Nobody left to email: the drop's buyer list no longer offers it.
  await page.goto(`/s/${slug}/admin/marketing`);
  await expect(page.getByTestId("marketing-email")).toContainText(subject);
  await page.getByRole("link", { name: "New email" }).click();
  await expect(page.getByLabel("Send to").locator("option", { hasText: "Buyers of Summer Sessions" })).toHaveText(
    "Buyers of Summer Sessions (0 people)",
  );
});
