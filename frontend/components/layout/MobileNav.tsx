"use client";

import Link from "next/link";
import { useState } from "react";

export function MobileNav({ links }: { links: { href: string; label: string }[] }) {
  const [open, setOpen] = useState(false);

  return (
    <>
      <button
        type="button"
        aria-label="Toggle menu"
        aria-expanded={open}
        onClick={() => setOpen((v) => !v)}
        className="lg:hidden flex items-center justify-center w-10 h-10 rounded-lg text-ink"
      >
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" aria-hidden="true">
          <line x1="4" y1="7" x2="20" y2="7" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" />
          <line x1="4" y1="12" x2="20" y2="12" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" />
          <line x1="4" y1="17" x2="20" y2="17" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" />
        </svg>
      </button>

      {open && (
        // Positioned against the <header> (the nearest positioned ancestor), so it drops below the
        // whole header bar instead of squeezing into the row of header buttons.
        <nav className="lg:hidden absolute left-0 right-0 top-full z-20 flex flex-col px-6 pb-3 bg-surface border-b border-border shadow-sm">
          {links.map((link) => (
            <Link
              key={link.href}
              href={link.href}
              onClick={() => setOpen(false)}
              className="py-3 text-[15px] border-b border-stone last:border-b-0"
            >
              {link.label}
            </Link>
          ))}
        </nav>
      )}
    </>
  );
}
