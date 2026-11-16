import Link from "next/link";
import { getStore } from "@/features/stores/api";
import { feedbackUrl, TESTER_GUIDE_PATH } from "@/lib/beta";
import { DEMO_STORE, storePath } from "@/lib/store-path";

/** The footer on the platform's own pages (landing, signup, tester guide). */
export async function PlatformFooter() {
  const demo = await getStore(DEMO_STORE).catch(() => null);
  const feedback = feedbackUrl();
  const linkClass = "text-[14px] text-ink hover:underline";

  return (
    <footer className="mt-auto bg-surface border-t border-border">
      <div className="max-w-6xl mx-auto px-6 md:px-12 py-10 flex flex-wrap items-start justify-between gap-8">
        <div className="flex flex-col leading-none text-ink">
          <span className="font-display text-xl font-semibold tracking-tight">Silvano</span>
          <span className="text-[10px] font-semibold tracking-[0.22em] uppercase text-ink-muted mt-0.5">Commerce</span>
          <p className="text-[14px] text-ink-muted leading-relaxed mt-3 max-w-xs">
            Online stores with AI search, for growing South African businesses.
          </p>
        </div>
        <nav aria-label="Platform">
          <ul className="flex flex-col gap-2">
            <li>
              <Link href="/signup" className={linkClass}>
                Create your store
              </Link>
            </li>
            {demo && (
              <li>
                <Link href={storePath(DEMO_STORE, "/")} className={linkClass}>
                  See a demo store
                </Link>
              </li>
            )}
            <li>
              <Link href={TESTER_GUIDE_PATH} className={linkClass}>
                Tester guide
              </Link>
            </li>
            {feedback && (
              <li>
                <a href={feedback} target="_blank" rel="noopener noreferrer" className={linkClass}>
                  Give feedback
                </a>
              </li>
            )}
          </ul>
        </nav>
      </div>
      <div className="border-t border-border">
        <div className="max-w-6xl mx-auto px-6 md:px-12 py-5 text-[13px] text-ink-muted">
          © {new Date().getFullYear()} Silvano Commerce
        </div>
      </div>
    </footer>
  );
}
