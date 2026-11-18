import { getProducts } from "@/features/products/api";
import { getCategories } from "@/features/categories/api";
import { getStoreSettings } from "@/features/store-settings/api";
import { getStoreVideos } from "@/features/videos/api";
import { getDrops } from "@/features/drops/api";
import { homepageSections, isHomepageSection } from "@/features/storefront/sections";
import { HomepageData } from "@/features/storefront/sections/types";

export default async function Home({ params }: PageProps<"/s/[store]">) {
  const { store } = await params;
  const settings = await getStoreSettings(store);
  // The store's chosen sections, in order. A key this frontend doesn't know yet is skipped rather than failing the page.
  const sections = settings.homepageSections.filter(isHomepageSection);

  const [products, categories, videos, drops] = await Promise.all([
    getProducts(store),
    getCategories(store).catch(() => []),
    // Only fetched when shown; a video outage never breaks the homepage.
    sections.includes("videos") ? getStoreVideos(store).catch(() => []) : Promise.resolve([]),
    sections.includes("drops") ? getDrops(store) : Promise.resolve([]),
  ]);
  const data: HomepageData = { store, settings, products, categories, videos, drops, now: new Date().getTime() };

  return (
    <main className="flex-1">
      <div className="max-w-6xl mx-auto px-6 md:px-12">
        {/* The hero brings its own top spacing; any other first section needs some below the header. */}
        {sections[0] !== "hero" && <div className="pt-12 md:pt-16" aria-hidden="true" />}
        {sections.map((key) => {
          const Section = homepageSections[key];
          return <Section key={key} {...data} />;
        })}
      </div>
    </main>
  );
}
