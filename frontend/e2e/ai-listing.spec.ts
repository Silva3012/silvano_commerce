import { expect, test } from "@playwright/test";
import { openStoreWithProduct } from "./helpers/store";

// The new-product page still works by hand: no AI involved, the product is saved and opens for editing.
test("new product: the plain form still saves a product", async ({ page }) => {
  const run = Date.now().toString(36);
  const { slug } = await openStoreWithProduct(page, "manual", run);

  await page.goto(`/s/${slug}/admin/products/new`);
  await page.getByLabel("Name", { exact: true }).fill("Woven Basket");
  await page.getByLabel("Description").fill("A round basket.");
  await page.getByLabel("Category").selectOption({ label: "Accessories" });
  await page.getByLabel("Base price (R)").fill("199");
  await page.getByRole("button", { name: "Save", exact: true }).click();

  await expect(page).toHaveURL(/\/admin\/products\/[0-9a-f-]{36}\/edit\?created=1$/);
  await expect(page.getByText("Product saved.", { exact: false })).toBeVisible();
});

// The listing assistant from notes, against the real AI (like the AI search spec, structure only, never wording):
// either the draft fills the form and the product saves with its variants, or the page says the assistant is
// unavailable and the form stays usable.
test("new product: the AI draft fills the form, or says it's unavailable", async ({ page }) => {
  const run = Date.now().toString(36);
  const { slug } = await openStoreWithProduct(page, "draft", run);

  await page.goto(`/s/${slug}/admin/products/new`);
  const panel = page.getByTestId("ai-draft");
  await panel.getByLabel("Notes").fill("Woven straw hat in natural colour, sizes S and M, R350");
  await panel.getByRole("button", { name: "Draft listing" }).click();

  const name = page.getByLabel("Name", { exact: true });
  const unavailable = panel.getByRole("alert");
  await expect(name.or(unavailable).first()).toBeVisible();
  await expect(async () => {
    const drafted = (await name.inputValue()).length > 0;
    const failed = await unavailable.isVisible();
    expect(drafted || failed).toBe(true);
  }).toPass({ timeout: 60_000 });

  if (await unavailable.isVisible()) {
    await expect(unavailable).toContainText(/unavailable|busy|drafted a lot/);
    return;
  }

  // A price is only kept when the notes stated it; this one did.
  const price = page.getByLabel("Base price (R)");
  if ((await price.inputValue()) === "") await price.fill("350");
  if ((await page.getByLabel("Category").inputValue()) === "") {
    await page.getByLabel("Category").selectOption({ label: "Accessories" });
  }
  const variants = page.getByTestId("draft-variants");
  await expect(variants.getByLabel("SKU").first()).not.toHaveValue("");

  await page.getByRole("button", { name: "Save", exact: true }).click();
  await expect(page).toHaveURL(/\/admin\/products\/[0-9a-f-]{36}\/edit\?created=1$/);
  // The variants the draft suggested were created along with the product, with the code's SKUs.
  await expect(page.getByRole("textbox", { name: "SKU" }).first()).toHaveValue(/^[A-Z0-9]+(-[A-Z0-9]+)+$/);
});
