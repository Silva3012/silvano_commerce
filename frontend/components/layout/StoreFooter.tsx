import Link from "next/link";
import { getCategories } from "@/features/categories/api";
import { getStorePolicies } from "@/features/store-policies/api";
import { getStoreSettings } from "@/features/store-settings/api";
import { getDrops } from "@/features/drops/api";
import { storePath } from "@/lib/store-path";
import { StoreContact } from "@/types/store-settings";

const MAX_CATEGORY_LINKS = 6;

/** "+27 82 123 4567" → "https://wa.me/27821234567" */
function whatsAppLink(number: string): string {
  return `https://wa.me/${number.replace(/\D/g, "")}`;
}

/** "021 555 0123" → "tel:0215550123", keeping a leading + */
function phoneLink(number: string): string {
  return `tel:${number.trim().startsWith("+") ? "+" : ""}${number.replace(/\D/g, "")}`;
}

function socialLinks(contact: StoreContact) {
  return [
    { label: "Instagram", href: contact.instagramUrl },
    { label: "Facebook", href: contact.facebookUrl },
    { label: "TikTok", href: contact.tikTokUrl },
    { label: "YouTube", href: contact.youTubeUrl },
  ].filter((link): link is { label: string; href: string } => Boolean(link.href));
}

function FooterHeading({ children }: { children: React.ReactNode }) {
  return <h2 className="font-sans text-[12px] font-semibold tracking-[0.14em] uppercase text-ink-muted mb-3">{children}</h2>;
}

/**
 * Every store page's footer: the store's own name, shop and account links, and whatever contact details and social
 * links the owner filled in. Empty ones are hidden, and so is the whole Contact column when there are none.
 */
export async function StoreFooter({ store }: { store: string }) {
  const [settings, categories, policies, drops] = await Promise.all([
    getStoreSettings(store).catch(() => null),
    getCategories(store).catch(() => []),
    getStorePolicies(store).catch(() => []),
    getDrops(store),
  ]);
  const storeName = settings?.storeName ?? "Store";
  const contact = settings?.contact;
  const socials = contact ? socialLinks(contact) : [];
  const hasContact = Boolean(contact && (contact.email || contact.phone || contact.whatsApp || contact.address || socials.length));
  const categoryLinks = [...categories].sort((a, b) => a.name.localeCompare(b.name)).slice(0, MAX_CATEGORY_LINKS);
  const linkClass = "text-[14px] text-ink hover:underline";

  return (
    <footer className="mt-auto bg-surface border-t border-border">
      <div className="max-w-6xl mx-auto px-6 md:px-12 py-12 grid gap-10 sm:grid-cols-2 lg:grid-cols-4">
        <div className="flex flex-col gap-3">
          <Link href={storePath(store, "/")} className="font-display text-xl font-semibold tracking-tight text-ink w-fit">
            {storeName}
          </Link>
          {settings?.heroSubtext && <p className="text-[14px] text-ink-muted leading-relaxed max-w-xs">{settings.heroSubtext}</p>}
        </div>

        <nav aria-label="Shop">
          <FooterHeading>Shop</FooterHeading>
          <ul className="flex flex-col gap-2">
            <li>
              <Link href={storePath(store, "/products")} className={linkClass}>
                All products
              </Link>
            </li>
            {drops.length > 0 && (
              <li>
                <Link href={storePath(store, "/drops")} className={linkClass}>
                  {settings?.dropsLabel ?? "Drops"}
                </Link>
              </li>
            )}
            {categoryLinks.map((category) => (
              <li key={category.id}>
                <Link href={storePath(store, `/products?category=${encodeURIComponent(category.name)}`)} className={linkClass}>
                  {category.name}
                </Link>
              </li>
            ))}
          </ul>
        </nav>

        <nav aria-label="Your account">
          <FooterHeading>Your account</FooterHeading>
          <ul className="flex flex-col gap-2">
            <li>
              <Link href={storePath(store, "/account")} className={linkClass}>
                Orders and account
              </Link>
            </li>
            <li>
              <Link href={storePath(store, "/cart")} className={linkClass}>
                Cart
              </Link>
            </li>
          </ul>
        </nav>

        {hasContact && contact && (
          <div>
            <FooterHeading>Contact</FooterHeading>
            <ul className="flex flex-col gap-2 text-[14px]">
              {contact.email && (
                <li>
                  <a href={`mailto:${contact.email}`} className={`${linkClass} break-all`}>
                    {contact.email}
                  </a>
                </li>
              )}
              {contact.phone && (
                <li>
                  <a href={phoneLink(contact.phone)} className={linkClass}>
                    {contact.phone}
                  </a>
                </li>
              )}
              {contact.whatsApp && (
                <li>
                  <a href={whatsAppLink(contact.whatsApp)} target="_blank" rel="noopener noreferrer" className={linkClass}>
                    WhatsApp {contact.whatsApp}
                  </a>
                </li>
              )}
              {contact.address && <li className="text-ink-muted whitespace-pre-line">{contact.address}</li>}
            </ul>
            {socials.length > 0 && (
              <ul className="flex flex-wrap gap-x-4 gap-y-2 mt-4" aria-label="Social media">
                {socials.map((social) => (
                  <li key={social.label}>
                    <a href={social.href} target="_blank" rel="noopener noreferrer" className={`${linkClass} font-medium`}>
                      {social.label}
                    </a>
                  </li>
                ))}
              </ul>
            )}
          </div>
        )}
      </div>

      <div className="border-t border-border">
        <div className="max-w-6xl mx-auto px-6 md:px-12 py-5 flex flex-wrap items-center justify-between gap-3 text-[13px] text-ink-muted">
          <span>
            © {new Date().getFullYear()} {storeName}
          </span>
          {policies.length > 0 && (
            <nav aria-label="Policies">
              <ul className="flex flex-wrap gap-x-5 gap-y-1">
                {policies.map((policy) => (
                  <li key={policy.kind}>
                    <Link href={storePath(store, `/policies/${policy.kind}`)} className="hover:underline">
                      {policy.title}
                    </Link>
                  </li>
                ))}
              </ul>
            </nav>
          )}
          <Link href="/" className="hover:underline">
            Powered by Silvano Commerce
          </Link>
        </div>
      </div>
    </footer>
  );
}
