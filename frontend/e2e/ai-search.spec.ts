import { test, expect } from "@playwright/test";

// Per SRS section 26 ("don't test AI by exact text"), extended to the frontend: this asserts
// the /search page always renders a valid, non-crashing state - either real results or the
// graceful-unavailable fallback - never asserting on specific AI-generated wording or products.
test("AI search: submitting a query renders results or a graceful fallback, never a crash", async ({ page }) => {
  await page.goto("/s/silvano");

  await page.getByPlaceholder(/Describe what you're looking for/).fill("affordable straight hair");
  await page.getByRole("button", { name: "Search" }).click();

  await expect(page).toHaveURL(/\/search\?q=/);
  await expect(page.getByRole("heading", { name: "Search" })).toBeVisible();

  const resultsOrFallback = page.getByText(/Searching for:|AI search is temporarily unavailable|searched a lot in a short time/);
  await expect(resultsOrFallback).toBeVisible({ timeout: 30_000 });
});
