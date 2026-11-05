import { expect, test, type Page } from "@playwright/test";

// Follows real emails: the stack's Mailpit (docker-compose) catches everything the API sends, and
// its API lets the test read the links a person would click.
const MAILPIT = process.env.MAILPIT_URL ?? "http://localhost:8025";

async function latestLink(to: string): Promise<string> {
  for (let attempt = 0; attempt < 20; attempt++) {
    const search = await fetch(`${MAILPIT}/api/v1/search?query=${encodeURIComponent(`to:"${to}"`)}`);
    const { messages } = (await search.json()) as { messages: { ID: string }[] };
    if (messages.length > 0) {
      // Newest first.
      const message = (await (await fetch(`${MAILPIT}/api/v1/message/${messages[0].ID}`)).json()) as { Text: string };
      const link = message.Text.match(/https?:\/\/\S+token=\S+/)?.[0];
      if (link) return link;
    }
    await new Promise((resolve) => setTimeout(resolve, 250));
  }
  throw new Error(`No email with a link arrived for ${to}`);
}

async function setPassword(page: Page, password: string, submit: string) {
  await page.getByLabel("New password").fill(password);
  await page.getByLabel("Confirm password").fill(password);
  await page.getByRole("button", { name: submit }).click();
}

test("onboarding: sign up and open a store, invite staff, reset the owner's password", async ({ page, browser }) => {
  test.setTimeout(90_000);
  const run = Date.now().toString(36);
  const storeName = `E2E Shop ${run}`;
  const slug = `e2e-shop-${run}`;
  const ownerEmail = `owner-${run}@e2e.test`;
  const staffEmail = `staff-${run}@e2e.test`;

  // Sign up from the platform landing page.
  await page.goto("/");
  await page.getByRole("link", { name: "Create your store" }).first().click();
  await expect(page).toHaveURL(/\/signup$/);
  await page.getByLabel("Store name").fill(storeName);
  await expect(page.getByLabel("Store address")).toHaveValue(slug);
  await expect(page.getByText("That address is available.")).toBeVisible();
  await page.getByLabel("Your email").fill(ownerEmail);
  await page.getByLabel("Password").fill("owner-password-1");
  await page.getByRole("button", { name: "Create store" }).click();
  await expect(page.getByText("Check your email")).toBeVisible();

  // The store stays closed until the email is confirmed.
  expect((await page.request.get(`/s/${slug}`)).status()).toBe(404);

  // Confirming opens the store and signs the owner in.
  await page.goto(await latestLink(ownerEmail));
  await page.getByRole("button", { name: "Confirm email and open my store" }).click();
  await expect(page).toHaveURL(new RegExp(`/s/${slug}/admin$`));
  await expect(page.getByRole("button", { name: `Sign out (${ownerEmail})` })).toBeVisible();
  expect((await page.request.get(`/s/${slug}`)).status()).toBe(200);

  // Invite a staff member.
  await page.getByRole("link", { name: "Team" }).click();
  await page.getByLabel("Email").fill(staffEmail);
  await page.getByRole("button", { name: "Send invite" }).click();
  await expect(page.getByText(`Invite sent to ${staffEmail}`)).toBeVisible();
  await expect(page.getByText("Invite pending")).toBeVisible();

  // The staff member accepts in their own browser and can't see owner-only pages.
  const staffContext = await browser.newContext();
  const staffPage = await staffContext.newPage();
  await staffPage.goto(await latestLink(staffEmail));
  await setPassword(staffPage, "staff-password-1", "Accept invite");
  await expect(staffPage).toHaveURL(new RegExp(`/s/${slug}/admin$`));
  await expect(staffPage.getByRole("link", { name: "Manage products" })).toBeVisible();
  await expect(staffPage.getByRole("link", { name: "Team" })).toHaveCount(0);
  await staffPage.goto(`/s/${slug}/admin/team`);
  await expect(staffPage).toHaveURL(new RegExp(`/s/${slug}/admin$`));
  await staffContext.close();

  // The owner forgets their password and resets it by email, in a fresh browser.
  const resetContext = await browser.newContext();
  const resetPage = await resetContext.newPage();
  await resetPage.goto(`/s/${slug}/admin`);
  await expect(resetPage).toHaveURL(new RegExp(`/s/${slug}/admin/login$`));
  await resetPage.getByRole("link", { name: "Forgot your password?" }).click();
  // The login page has an Email field too: wait for the navigation before filling.
  await expect(resetPage).toHaveURL(new RegExp(`/s/${slug}/admin/forgot-password$`));
  await resetPage.getByLabel("Email").fill(ownerEmail);
  await resetPage.getByRole("button", { name: "Email me a reset link" }).click();
  await expect(resetPage.getByRole("status")).toContainText("we've emailed them a link");
  await resetPage.goto(await latestLink(ownerEmail));
  await setPassword(resetPage, "owner-password-2", "Save new password");
  await expect(resetPage.getByText("Password updated.")).toBeVisible();
  await resetPage.getByLabel("Email").fill(ownerEmail);
  await resetPage.getByLabel("Password").fill("owner-password-2");
  await resetPage.getByRole("button", { name: "Sign in" }).click();
  await expect(resetPage).toHaveURL(new RegExp(`/s/${slug}/admin$`));
  await resetContext.close();
});
