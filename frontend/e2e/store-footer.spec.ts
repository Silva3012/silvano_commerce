import { expect, test } from "@playwright/test";
import { latestLink } from "./helpers/mailpit";

/**
 * The store footer: with no contact details it shows only the shop and account links; once the owner fills in the
 * contact form (a link to another site is refused), the footer shows them, with WhatsApp and phone as tap-to-contact
 * links. The platform's own pages have their own footer.
 */
test("store footer: contact details from the admin form appear in the footer", async ({ page }) => {
  test.setTimeout(90_000);
  const run = Date.now().toString(36);
  const slug = `e2e-footer-${run}`;
  const ownerEmail = `footer-${run}@e2e.test`;

  await page.goto("/signup");
  await expect(page.locator("footer")).toContainText("Silvano Commerce");
  await page.getByLabel("Store name").fill(`E2E Footer ${run}`);
  await expect(page.getByLabel("Store address")).toHaveValue(slug);
  await page.getByLabel("Your email").fill(ownerEmail);
  await page.getByLabel("Password").fill("owner-password-1");
  await page.getByRole("button", { name: "Create store" }).click();
  await expect(page.getByText("Check your email")).toBeVisible();
  await page.goto(await latestLink(ownerEmail));
  await page.getByRole("button", { name: "Confirm email and open my store" }).click();
  await expect(page).toHaveURL(new RegExp(`/s/${slug}/admin$`));

  // No contact details yet: no Contact column.
  await page.goto(`/s/${slug}`);
  const footer = page.locator("footer");
  await expect(footer.getByRole("link", { name: "All products" })).toBeVisible();
  await expect(footer.getByRole("link", { name: "Powered by Silvano Commerce" })).toBeVisible();
  await expect(footer.getByText("Contact", { exact: true })).toHaveCount(0);

  await page.goto(`/s/${slug}/admin/settings`);
  const form = page.locator("form").filter({ has: page.getByRole("button", { name: "Save contact details" }) });
  await form.getByLabel("Email").fill("hello@footer.test");
  await form.getByLabel("WhatsApp").fill("+27 82 123 4567");
  await form.getByLabel("Address").fill("14 Bree Street\nCape Town");
  await form.getByLabel("Instagram").fill("https://evil.example/shop");
  await form.getByRole("button", { name: "Save contact details" }).click();
  await expect(form.getByText("The Instagram link should be your Instagram page")).toBeVisible();
  // The refused save keeps everything else the owner typed (the form used to come back empty).
  await expect(form.getByLabel("Email")).toHaveValue("hello@footer.test");
  await expect(form.getByLabel("WhatsApp")).toHaveValue("+27 82 123 4567");

  await form.getByLabel("Instagram").fill("instagram.com/footer-shop");
  await form.getByRole("button", { name: "Save contact details" }).click();
  await expect(page.getByText("Contact details saved.")).toBeVisible();

  await page.goto(`/s/${slug}/products`);
  await expect(footer.getByText("Contact", { exact: true })).toBeVisible();
  await expect(footer.getByRole("link", { name: "hello@footer.test" })).toHaveAttribute("href", "mailto:hello@footer.test");
  await expect(footer.getByRole("link", { name: /WhatsApp/ })).toHaveAttribute("href", "https://wa.me/27821234567");
  await expect(footer.getByRole("link", { name: "Instagram" })).toHaveAttribute("href", "https://instagram.com/footer-shop");
  await expect(footer.getByText("14 Bree Street")).toBeVisible();
});
