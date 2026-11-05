import { expect, test } from "@playwright/test";
import { latestLink, setPassword } from "./helpers/mailpit";

// Follows real emails through the stack's Mailpit inbox (see helpers/mailpit.ts).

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
  await expect(resetPage.getByRole("status")).toContainText("we've emailed it a link");
  await resetPage.goto(await latestLink(ownerEmail));
  await setPassword(resetPage, "owner-password-2", "Save new password");
  await expect(resetPage.getByText("Password updated.")).toBeVisible();
  await resetPage.getByLabel("Email").fill(ownerEmail);
  await resetPage.getByLabel("Password").fill("owner-password-2");
  await resetPage.getByRole("button", { name: "Sign in" }).click();
  await expect(resetPage).toHaveURL(new RegExp(`/s/${slug}/admin$`));
  await resetContext.close();
});
