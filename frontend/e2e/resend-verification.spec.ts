import { expect, test } from "@playwright/test";
import { latestLink } from "./helpers/mailpit";

// Follows real emails through the stack's Mailpit inbox (see helpers/mailpit.ts).

/** Waits for a newer link than `previous` to arrive for that address. */
async function newerLink(to: string, previous: string): Promise<string> {
  for (let attempt = 0; attempt < 20; attempt++) {
    const link = await latestLink(to);
    if (link !== previous) return link;
    await new Promise((resolve) => setTimeout(resolve, 250));
  }
  throw new Error(`No new link arrived for ${to}`);
}

test("signup: the confirmation email can be sent again, and only the newest link opens the store", async ({ page }) => {
  test.setTimeout(90_000);
  const run = Date.now().toString(36);
  const slug = `e2e-resend-${run}`;
  const ownerEmail = `resend-${run}@e2e.test`;

  await page.goto("/signup");
  await page.getByLabel("Store name").fill(`E2E Resend ${run}`);
  await expect(page.getByLabel("Store address")).toHaveValue(slug);
  await page.getByLabel("Your email").fill(ownerEmail);
  await page.getByLabel("Password").fill("owner-password-1");
  await page.getByRole("button", { name: "Create store" }).click();
  await expect(page.getByText("Check your email")).toBeVisible();
  const firstLink = await latestLink(ownerEmail);

  // Straight after signup it's one button: the address and email are already known.
  await page.getByRole("button", { name: "Resend email" }).click();
  await expect(page.getByText(`We sent a new link to ${ownerEmail}`)).toBeVisible();
  const secondLink = await newerLink(ownerEmail, firstLink);

  // Later, from its own page: a wrong email gets the same answer as a right one, and nothing is sent.
  await page.goto("/signup");
  await page.getByRole("link", { name: "Send the confirmation link again" }).click();
  await expect(page).toHaveURL(/\/signup\/resend$/);
  await page.getByLabel("Store address").fill(slug);
  await page.getByLabel("The email you signed up with").fill(`someone-else-${run}@e2e.test`);
  await page.getByRole("button", { name: "Send a new link" }).click();
  await expect(page.getByRole("status")).toContainText("If that store is waiting to be confirmed");
  expect(await latestLink(ownerEmail)).toBe(secondLink);

  // The first link no longer works, and its error page offers a new one.
  await page.goto(firstLink);
  await page.getByRole("button", { name: "Confirm email and open my store" }).click();
  await expect(page.getByText("This link is invalid or has expired.")).toBeVisible();
  await expect(page.getByRole("link", { name: "Get a new confirmation link" })).toBeVisible();

  // The newest one opens the store.
  await page.goto(secondLink);
  await page.getByRole("button", { name: "Confirm email and open my store" }).click();
  await expect(page).toHaveURL(new RegExp(`/s/${slug}/admin$`));
  expect((await page.request.get(`/s/${slug}`)).status()).toBe(200);
});
