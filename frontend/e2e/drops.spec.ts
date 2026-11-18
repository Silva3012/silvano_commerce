import { readFileSync } from "node:fs";
import { expect, test } from "@playwright/test";
import { guestOrder, openStoreWithProduct } from "./helpers/store";

/**
 * Drops: an owner creates a drop with a date and place, puts a product in it, and the storefront shows it on the
 * product's page and on the drop's own page. The drop lists its buyers, the owner downloads the ones who agreed to
 * marketing, and deleting the drop leaves the product on sale.
 */
test("drops: group a product, show it in the store, list its buyers and download the marketing list", async ({ page }) => {
  test.setTimeout(150_000);
  const run = Date.now().toString(36);
  const { slug, productId } = await openStoreWithProduct(page, "drops", run, { name: "General Admission", price: 150 });
  const thandi = `thandi-${run}@e2e.test`;
  const sipho = `sipho-${run}@e2e.test`;

  // Create the drop; the date is entered in South African time.
  await page.locator("main").getByRole("link", { name: "Drops", exact: true }).click();
  await expect(page.getByText("No drops yet.")).toBeVisible();
  await page.getByLabel("Name").fill("Summer Sessions");
  await page.getByLabel(/Date and time/).fill("2026-12-12T20:00");
  await page.getByLabel(/Place/).fill("The Old Biscuit Mill, Cape Town");
  await page.getByRole("button", { name: "Create drop" }).click();
  await expect(page.getByRole("heading", { name: "Summer Sessions" })).toBeVisible();
  await expect(page.getByLabel(/Date and time/)).toHaveValue("2026-12-12T20:00");

  // While the drop has nothing on sale, shoppers aren't shown a Drops link.
  const shopper = await page.context().browser()!.newPage();
  await shopper.goto(`/s/${slug}`);
  await expect(shopper.locator("header").getByRole("link", { name: "Drops", exact: true })).toHaveCount(0);

  // Put the product in it.
  await page.getByRole("checkbox", { name: /General Admission/ }).check();
  await page.getByRole("button", { name: "Save products" }).click();
  await expect(page.getByText("Products saved.")).toBeVisible();
  await expect(page.getByRole("checkbox", { name: /General Admission/ })).toBeChecked();

  // The storefront: header → Drops → the drop's card → its page → the product, whose page names the drop.
  await shopper.reload();
  await expect(shopper.locator("footer").getByRole("link", { name: "Drops", exact: true })).toBeVisible();
  await shopper.locator("header").getByRole("link", { name: "Drops", exact: true }).click();
  await expect(shopper.getByRole("heading", { name: "Drops", level: 1 })).toBeVisible();
  const card = shopper.getByTestId("drop-card");
  await expect(card).toHaveCount(1);
  await expect(card).toContainText("Summer Sessions");
  await expect(card).toContainText("The Old Biscuit Mill, Cape Town");
  await expect(card).toContainText("1 item");
  await card.click();
  await expect(shopper.getByRole("heading", { name: "Summer Sessions" })).toBeVisible();
  await shopper.locator("main").getByText("General Admission").click();
  const partOf = shopper.getByText(/^Part of/);
  await expect(partOf).toContainText("12 December 2026");
  await expect(partOf).toContainText("20:00");
  await expect(partOf).toContainText("The Old Biscuit Mill, Cape Town");
  await expect(partOf.getByRole("link", { name: "Summer Sessions" })).toBeVisible();

  // The owner renames drops (in the homepage layout settings, a second tab signed in as the owner); the storefront's
  // link, page heading and title follow.
  const settings = await page.context().newPage();
  await settings.goto(`/s/${slug}/admin/settings`);
  await expect(settings.getByLabel("Name for drops")).toHaveValue("Drops");
  await settings.getByLabel("Name for drops").fill("  Events ");
  await settings.getByRole("button", { name: "Save homepage layout" }).click();
  await expect(settings.getByText("Homepage layout saved.")).toBeVisible();
  await expect(settings.getByLabel("Name for drops")).toHaveValue("Events");
  await settings.close();
  await shopper.goto(`/s/${slug}`);
  await expect(shopper.locator("header").getByRole("link", { name: "Drops", exact: true })).toHaveCount(0);
  await expect(shopper.locator("footer").getByRole("link", { name: "Events", exact: true })).toBeVisible();
  await shopper.locator("header").getByRole("link", { name: "Events", exact: true }).click();
  await expect(shopper.getByRole("heading", { name: "Events", level: 1 })).toBeVisible();
  await expect(shopper).toHaveTitle(/Events/);
  await shopper.close();

  // Two buyers, one agrees to marketing.
  await guestOrder(page, slug, productId, "Thandi Nkosi", thandi, true);
  await guestOrder(page, slug, productId, "Sipho Dube", sipho, false);

  await page.reload();
  const buyers = page.getByTestId("drop-buyer");
  await expect(buyers).toHaveCount(2);
  await expect(buyers.filter({ hasText: thandi })).toContainText("R150.00");
  await expect(buyers.filter({ hasText: thandi })).toContainText("Yes");
  await expect(buyers.filter({ hasText: sipho })).toContainText("No");

  const [download] = await Promise.all([
    page.waitForEvent("download"),
    page.getByRole("link", { name: "Download marketing list (CSV)" }).click(),
  ]);
  expect(download.suggestedFilename()).toMatch(new RegExp(`^${slug}-drop-marketing-list-\\d{4}-\\d{2}-\\d{2}\\.csv$`));
  const csv = readFileSync(await download.path(), "utf8");
  expect(csv).toContain(thandi);
  expect(csv).not.toContain(sipho);

  // Deleting the drop keeps the product on sale, no longer grouped.
  page.once("dialog", (dialog) => dialog.accept());
  await page.getByRole("button", { name: "Delete drop" }).click();
  await expect(page.getByText("No drops yet.")).toBeVisible();
  await page.goto(`/s/${slug}/products/${productId}`);
  await expect(page.getByRole("heading", { name: "General Admission" })).toBeVisible();
  await expect(page.getByText(/^Part of/)).toHaveCount(0);
});
