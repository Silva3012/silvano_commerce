"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";

export function MoreMenu({ links }: { links: { href: string; label: string }[] }) {
  const [open, setOpen] = useState(false);
  const ref = useRef<HTMLDivElement>(null);

  // The header lives in the store layout and survives client-side navigations, so the menu
  // has to close itself on outside clicks and Escape rather than relying on a page reload.
  useEffect(() => {
    if (!open) return;
    function onPointerDown(e: PointerEvent) {
      if (!ref.current?.contains(e.target as Node)) setOpen(false);
    }
    function onKeyDown(e: KeyboardEvent) {
      if (e.key === "Escape") setOpen(false);
    }
    document.addEventListener("pointerdown", onPointerDown);
    document.addEventListener("keydown", onKeyDown);
    return () => {
      document.removeEventListener("pointerdown", onPointerDown);
      document.removeEventListener("keydown", onKeyDown);
    };
  }, [open]);

  return (
    <div ref={ref} className="relative">
      <button
        type="button"
        aria-expanded={open}
        aria-haspopup="true"
        onClick={() => setOpen((v) => !v)}
        className="flex items-center gap-1 text-[15px] font-medium text-ink"
      >
        More
        <svg width="12" height="12" viewBox="0 0 24 24" fill="none" aria-hidden="true" className={open ? "rotate-180" : ""}>
          <path d="M6 9l6 6 6-6" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" />
        </svg>
      </button>

      {open && (
        <div className="absolute right-0 top-full mt-3 min-w-48 bg-surface border border-border rounded-lg shadow-sm py-2 z-20">
          {links.map((link) => (
            <Link
              key={link.href}
              href={link.href}
              onClick={() => setOpen(false)}
              className="block px-4 py-2 text-[15px] text-ink hover:bg-stone"
            >
              {link.label}
            </Link>
          ))}
        </div>
      )}
    </div>
  );
}
