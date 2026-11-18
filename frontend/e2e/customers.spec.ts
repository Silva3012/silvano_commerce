import { readFileSync } from "node:fs";
import { expect, test } from "@playwright/test";
import { guestOrder, openStoreWithProduct } from "./helpers/store";

/**
 * Customers: the marketing box at checkout starts unticked; the store's Customers page lists every buyer with orders,
 * amount spent and consent, searches and filters them, shows one customer's orders, and the owner's marketing list
 * download contains only the customers who agreed.
 */
test("customers: consent at checkout, the admin customer list, and the marketing list download", async ({ page }) => {
  test.setTimeout(120_000);
  const run = Date.now().toString(36);
  const { slug, productId } = await openStoreWithProduct(page, "customers", run);
  const thandi = `thandi-${run}@e2e.test`;
  const sipho = `sipho-${run}@e2e.test`;

  await guestOrder(page, slug, productId, "Thandi Nkosi", thandi, true);
  await guestOrder(page, slug, productId, "Sipho Dube", sipho, false);

  await page.goto(`/s/${slug}/admin`);
  await page.locator("main").getByRole("link", { name: "Customers", exact: true }).click();
  const rows = page.getByTestId("admin-customer");
  await expect(rows).toHaveCount(2);
  await expect(rows.filter({ hasText: thandi })).toContainText("Yes, since");
  await expect(rows.filter({ hasText: thandi })).toContainText("R250.00");
  await expect(rows.filter({ hasText: sipho })).toContainText("No");

  await page.getByLabel("Agreed to marketing only").check();
  await page.getByRole("button", { name: "Filter" }).click();
  await expect(rows).toHaveCount(1);
  await expect(rows.first()).toContainText(thandi);

  await page.getByRole("link", { name: "Clear" }).click();
  await expect(page).toHaveURL(new RegExp(`/s/${slug}/admin/customers$`));
  await expect(page.getByLabel("Agreed to marketing only")).not.toBeChecked();
  await page.getByLabel("Search customers").fill("dube");
  await page.getByRole("button", { name: "Filter" }).click();
  await expect(rows).toHaveCount(1);
  await rows.first().getByRole("link", { name: "Sipho Dube" }).click();
  await expect(page.getByRole("heading", { name: "Sipho Dube" })).toBeVisible();
  await expect(page.getByText("Not agreed")).toBeVisible();
  await expect(page.getByText("1 × Canvas Tote")).toBeVisible();

  // The owner's download: only the customer who agreed.
  await page.goto(`/s/${slug}/admin/customers`);
  const [download] = await Promise.all([
    page.waitForEvent("download"),
    page.getByRole("link", { name: "Download marketing list (CSV)" }).click(),
  ]);
  expect(download.suggestedFilename()).toMatch(new RegExp(`^${slug}-marketing-list-\\d{4}-\\d{2}-\\d{2}\\.csv$`));
  const csv = readFileSync(await download.path(), "utf8");
  expect(csv.startsWith("﻿Name,Email,Consent given (UTC)")).toBeTruthy();
  expect(csv).toContain(thandi);
  expect(csv).not.toContain(sipho);
});
