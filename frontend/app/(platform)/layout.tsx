import Link from "next/link";
import { PlatformFooter } from "@/components/layout/PlatformFooter";
import { BetaBanner } from "@/components/layout/BetaBanner";

/** The platform's own pages (landing, signup) - not any one store's, so no store header or cart. */
export default function PlatformLayout({ children }: LayoutProps<"/">) {
  return (
    <>
      <BetaBanner />
      <header className="bg-surface border-b border-border">
        <div className="max-w-6xl mx-auto px-6 md:px-12 py-5 flex items-center justify-between gap-6">
          <Link href="/" className="flex flex-col leading-none text-ink">
            <span className="font-display text-2xl font-semibold tracking-tight">Silvano</span>
            <span className="text-[10px] font-semibold tracking-[0.22em] uppercase text-ink-muted mt-0.5">Commerce</span>
          </Link>
          <Link
            href="/signup"
            className="px-4 py-2 rounded-full bg-ink text-white text-[13px] font-semibold"
          >
            Create your store
          </Link>
        </div>
      </header>
      {children}
      <PlatformFooter />
    </>
  );
}
