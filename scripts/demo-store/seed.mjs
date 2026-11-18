#!/usr/bin/env node
// Fills a store with a demo catalogue (catalogue.json by default), through the normal admin API: the same
// validation and rules a real retailer's admin hits. Safe to run again: existing categories, products
// and variants (matched by name / SKU) are updated rather than duplicated.
//
// Usage (Node 22+, no dependencies):
//   API_URL=https://<api-host> STORE=silvano OWNER_EMAIL=you@example.com OWNER_PASSWORD='...' \
//     node scripts/demo-store/seed.mjs [--reset-stock] [--replace-images]
//
//   CATALOGUE=<path>  optional: another catalogue file, e.g. scripts/demo-store/events/catalogue.json.
//                     Its photos are read from an images/ folder next to it.
//
//   --reset-stock     also reset stock on variants that already exist (otherwise only new variants get
//                     the catalogue's stock, so test orders placed since aren't undone)
//   --replace-images  re-upload photos for products that already have one

import { readFile } from "node:fs/promises";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const here = dirname(fileURLToPath(import.meta.url));
const args = new Set(process.argv.slice(2));
const resetStock = args.has("--reset-stock");
const replaceImages = args.has("--replace-images");

const { API_URL, STORE, OWNER_EMAIL, OWNER_PASSWORD } = process.env;
if (!API_URL || !STORE || !OWNER_EMAIL || !OWNER_PASSWORD) {
  console.error("Set API_URL, STORE, OWNER_EMAIL and OWNER_PASSWORD (see the comment at the top of this file).");
  process.exit(1);
}

let token = "";

async function api(method, path, body) {
  const isForm = body instanceof FormData;
  const response = await fetch(`${API_URL.replace(/\/$/, "")}${path}`, {
    method,
    headers: {
      "X-Store": STORE,
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...(body && !isForm ? { "Content-Type": "application/json" } : {}),
    },
    body: body === undefined ? undefined : isForm ? body : JSON.stringify(body),
  });
  const text = await response.text();
  if (!response.ok) {
    throw new Error(`${method} ${path} -> ${response.status}: ${text}`);
  }
  return text ? JSON.parse(text) : undefined;
}

const cataloguePath = process.env.CATALOGUE ? resolve(process.env.CATALOGUE) : join(here, "catalogue.json");
const catalogueDir = dirname(cataloguePath);
const catalogue = JSON.parse(await readFile(cataloguePath, "utf8"));
const productIds = new Map();
const counts = { categoriesCreated: 0, productsCreated: 0, productsUpdated: 0, variantsCreated: 0, variantsUpdated: 0, stockSet: 0, imagesUploaded: 0 };

// 1. Sign in as the store's owner (settings are owner-only).
const login = await api("POST", "/api/auth/login", { email: OWNER_EMAIL, password: OWNER_PASSWORD });
if (login.role !== "Owner") {
  throw new Error(`Signed in as ${login.role}; the store owner's account is needed to change store settings.`);
}
token = login.accessToken;
console.log(`Signed in to "${STORE}" as ${login.email}.`);

// 2. Store settings: name, homepage copy, and the description the AI features use.
await api("PUT", "/api/store-settings", catalogue.settings);
console.log(`Store settings set ("${catalogue.settings.storeName}").`);

// 3. Categories, matched by name.
const categories = await api("GET", "/api/categories?includeInactive=true");
const categoryIds = new Map(categories.map((c) => [c.name.toLowerCase(), c.id]));
for (const category of catalogue.categories) {
  if (!categoryIds.has(category.name.toLowerCase())) {
    const created = await api("POST", "/api/categories", category);
    categoryIds.set(category.name.toLowerCase(), created.id);
    counts.categoriesCreated++;
  }
}

// 4. Products, their variants, stock and photo.
const existingProducts = await api("GET", "/api/products?includeInactive=true");
for (const item of catalogue.products) {
  const fields = {
    name: item.name,
    description: item.description,
    categoryId: categoryIds.get(item.category.toLowerCase()),
    basePrice: item.basePrice,
  };
  let product = existingProducts.find((p) => p.name.toLowerCase() === item.name.toLowerCase());
  if (product) {
    product = await api("PUT", `/api/products/${product.id}`, fields);
    counts.productsUpdated++;
  } else {
    product = await api("POST", "/api/products", fields);
    counts.productsCreated++;
  }

  productIds.set(item.name.toLowerCase(), product.id);
  const detail = await api("GET", `/api/products/${product.id}?includeInactive=true`);
  const variantsBySku = new Map(detail.variants.map((v) => [v.sku.toLowerCase(), v]));
  for (const v of item.variants) {
    const variantFields = {
      sku: v.sku,
      length: v.length ?? null,
      colour: v.colour ?? null,
      texture: v.texture ?? null,
      size: v.size ?? null,
      price: v.price,
    };
    const existing = variantsBySku.get(v.sku.toLowerCase());
    let variantId;
    if (existing) {
      await api("PUT", `/api/products/${product.id}/variants/${existing.id}`, variantFields);
      variantId = existing.id;
      counts.variantsUpdated++;
    } else {
      variantId = (await api("POST", `/api/products/${product.id}/variants`, variantFields)).id;
      counts.variantsCreated++;
    }
    if (!existing || resetStock) {
      await api("PUT", `/api/inventory/${variantId}`, { quantity: v.stock });
      counts.stockSet++;
    }
  }

  if (item.image && (!detail.imageUrl || replaceImages)) {
    const form = new FormData();
    const bytes = await readFile(join(catalogueDir, "images", item.image));
    form.set("file", new Blob([bytes], { type: "image/jpeg" }), item.image);
    await api("POST", `/api/products/${product.id}/image`, form);
    counts.imagesUploaded++;
  }
  console.log(`  ${item.name}: ${item.variants.length} variant(s)`);
}

// 5. Homepage layout (optional): which sections show, in order, plus the spotlight product and the product whose
//    photo the hero shows (both by name), and what the store calls drops. The layout is saved as a whole, so leaving
//    one out clears it.
if (catalogue.homepage) {
  const { sections, spotlightProduct, heroProduct, dropsLabel } = catalogue.homepage;
  const productIdByName = (name, what) => {
    if (!name) return null;
    const id = productIds.get(name.toLowerCase())
      ?? existingProducts.find((p) => p.name.toLowerCase() === name.toLowerCase())?.id;
    if (!id) throw new Error(`${what} product "${name}" isn't in the store.`);
    return id;
  };
  const spotlightProductId = productIdByName(spotlightProduct, "Spotlight");
  const heroProductId = productIdByName(heroProduct, "Hero image");
  await api("PUT", "/api/store-settings/homepage", { homepageSections: sections, spotlightProductId, heroProductId, dropsLabel: dropsLabel ?? "" });
  const extras = [
    spotlightProduct && `spotlight: ${spotlightProduct}`,
    heroProduct && `hero image: ${heroProduct}`,
    dropsLabel && `drops called: ${dropsLabel}`,
  ].filter(Boolean);
  console.log(`Homepage layout set: ${sections.join(", ")}${extras.length ? ` (${extras.join("; ")})` : ""}.`);
}

console.log("\nDone:", counts);
