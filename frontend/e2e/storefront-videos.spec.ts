import { test, expect, Page } from "@playwright/test";
import { latestLink } from "./helpers/mailpit";

const API = process.env.API_URL ?? "http://localhost:5172";

/** Signs up a fresh store with a ticket and a T-shirt, so layout changes never touch the stores other specs use. */
async function openFreshStore(page: Page, run: string) {
  const slug = `e2e-dj-${run}`;
  const ownerEmail = `dj-owner-${run}@e2e.test`;
  const password = "owner-password-1";

  await page.goto("/signup");
  await page.getByLabel("Store name").fill(`E2E DJ ${run}`);
  await expect(page.getByLabel("Store address")).toHaveValue(slug);
  await page.getByLabel("Your email").fill(ownerEmail);
  await page.getByLabel("Password").fill(password);
  await page.getByRole("button", { name: "Create store" }).click();
  await expect(page.getByText("Check your email")).toBeVisible();
  await page.goto(await latestLink(ownerEmail));
  await page.getByRole("button", { name: "Confirm email and open my store" }).click();
  await expect(page).toHaveURL(new RegExp(`/s/${slug}/admin$`));

  const call = async (method: string, path: string, token: string | null, body?: unknown) => {
    const response = await page.request.fetch(`${API}${path}`, {
      method,
      headers: { "X-Store": slug, "Content-Type": "application/json", ...(token ? { Authorization: `Bearer ${token}` } : {}) },
      data: body === undefined ? undefined : JSON.stringify(body),
    });
    expect(response.ok(), `${method} ${path} → ${response.status()}`).toBeTruthy();
    return response.status() === 204 ? null : response.json();
  };
  const { accessToken } = await call("POST", "/api/auth/login", null, { email: ownerEmail, password });
  for (const [categoryName, productName, price] of [
    ["Tickets", "General Admission", 150],
    ["Merchandise", "Logo T-Shirt", 300],
  ] as const) {
    const category = await call("POST", "/api/categories", accessToken, { name: categoryName });
    const product = await call("POST", "/api/products", accessToken, { name: productName, categoryId: category.id, basePrice: price });
    const variant = await call("POST", `/api/products/${product.id}/variants`, accessToken, { sku: `${productName}-${run}`, price });
    await call("PUT", `/api/inventory/${variant.id}`, accessToken, { quantity: 50 });
  }
  return { slug };
}

/**
 * A DJ's store: the owner adds YouTube videos (an invalid link is refused), edits, reorders, hides and deletes them,
 * switches the homepage to the "Events & media" layout with a ticket in the spotlight, and the storefront then shows
 * the videos (click to play, privacy-enhanced player) above the ticket and merchandise shelves.
 */
test("storefront videos: manage YouTube videos and show them with the Events & media layout", async ({ page }) => {
  test.setTimeout(90_000);
  // YouTube itself is stubbed: what's checked is what the storefront asks it for, not that YouTube is up.
  const youTubeRequests: string[] = [];
  await page.route(/https:\/\/(i\.ytimg\.com|www\.youtube-nocookie\.com)\/.*/, async (route) => {
    youTubeRequests.push(route.request().url());
    await route.fulfill({ contentType: "text/html", body: "<p>YouTube (stub)</p>" });
  });

  const { slug } = await openFreshStore(page, Date.now().toString(36));

  // Before choosing a layout, the store has the standard homepage.
  await page.goto(`/s/${slug}`);
  await expect(page.getByRole("heading", { name: "Shop by category" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "Featured products" })).toBeVisible();

  await page.goto(`/s/${slug}/admin`);
  await page.getByRole("link", { name: "Manage videos" }).click();
  await expect(page.getByText("No videos yet.")).toBeVisible();

  const addForm = page.locator("form").filter({ has: page.getByRole("button", { name: "Add video" }) });
  const addVideo = async (title: string, url: string) => {
    await addForm.getByLabel("Title").fill(title);
    await addForm.getByLabel("YouTube link").fill(url);
    await addForm.getByRole("button", { name: "Add video" }).click();
  };

  await addVideo("Summer Sessions", "https://youtu.be/Aa1Aa1Aa1Aa");
  await expect(page.getByTestId("admin-video")).toHaveCount(1);

  // Not a YouTube video: refused with a message, nothing added.
  await addVideo("Not a video", "https://vimeo.com/123456");
  await expect(addForm.getByRole("alert")).toContainText("isn't a YouTube video link");
  await expect(page.getByTestId("admin-video")).toHaveCount(1);

  await addVideo("Live at the beach", "https://www.youtube.com/watch?v=Bb2Bb2Bb2Bb&t=30s");
  await addVideo("Old mix", "https://www.youtube.com/shorts/Cc3Cc3Cc3Cc");
  await expect(page.getByTestId("admin-video")).toHaveCount(3);

  // Edit the first video's title.
  const first = page.getByTestId("admin-video").first();
  await first.getByText("Edit").click();
  await first.getByLabel("Title").fill("Summer Sessions 2026 recap");
  await first.getByRole("button", { name: "Save" }).click();
  await expect(page.getByTestId("admin-video").first()).toContainText("Summer Sessions 2026 recap");

  // Move "Live at the beach" to the top, then hide "Old mix".
  await page.getByRole("button", { name: "Move Live at the beach up" }).click();
  await expect(page.getByTestId("admin-video").first()).toContainText("Live at the beach");
  await page.getByTestId("admin-video").filter({ hasText: "Old mix" }).getByRole("button", { name: "Hide" }).click();
  await expect(page.getByTestId("admin-video").filter({ hasText: "Old mix" })).toContainText("Hidden");

  // Homepage layout: the Events & media preset, with the ticket in the spotlight.
  await page.goto(`/s/${slug}/admin/settings`);
  await page.getByRole("button", { name: "Events & media" }).click();
  await page.getByLabel("Spotlight product").selectOption({ label: "General Admission" });
  await page.getByRole("button", { name: "Save homepage layout" }).click();
  await expect(page.getByText("Homepage layout saved.")).toBeVisible();

  await page.goto(`/s/${slug}`);
  await expect(page.getByRole("heading", { name: "Watch" })).toBeVisible();
  await expect(page.getByRole("button", { name: "Play video: Live at the beach" })).toBeVisible();
  await expect(page.getByRole("button", { name: "Play video: Summer Sessions 2026 recap" })).toBeVisible();
  await expect(page.getByRole("button", { name: /Play video: Old mix/ })).toHaveCount(0);
  await expect(page.getByRole("heading", { name: "General Admission" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "Tickets" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "Merchandise" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "Shop by category" })).toHaveCount(0);

  // Before play, each video shows its thumbnail, filling the player box (a zero-size thumbnail box has broken before).
  const thumbnail = page.getByRole("button", { name: "Play video: Live at the beach" }).locator("img");
  await expect(thumbnail).toHaveAttribute("src", /Bb2Bb2Bb2Bb/);
  const box = await thumbnail.boundingBox();
  expect(box?.height ?? 0).toBeGreaterThan(100);

  // No player loads until the shopper presses play; then it's the privacy-enhanced one.
  await expect(page.locator("iframe")).toHaveCount(0);
  await page.getByRole("button", { name: "Play video: Live at the beach" }).click();
  const player = page.locator('iframe[title="Live at the beach"]');
  await expect(player).toHaveAttribute("src", /^https:\/\/www\.youtube-nocookie\.com\/embed\/Bb2Bb2Bb2Bb\?/);

  // Delete a video (after confirming); it's gone from admin and the storefront.
  await page.goto(`/s/${slug}/admin/videos`);
  page.once("dialog", (dialog) => dialog.accept());
  await page.getByTestId("admin-video").filter({ hasText: "Summer Sessions 2026 recap" }).getByRole("button", { name: "Delete" }).click();
  await expect(page.getByTestId("admin-video")).toHaveCount(2);
  await page.goto(`/s/${slug}`);
  await expect(page.getByRole("button", { name: /Play video: Summer Sessions/ })).toHaveCount(0);
  await expect(page.getByRole("button", { name: "Play video: Live at the beach" })).toBeVisible();

  expect(youTubeRequests.some((url) => url.startsWith("https://www.youtube-nocookie.com/embed/Bb2Bb2Bb2Bb"))).toBeTruthy();
});
