import Link from "next/link";

export function BackLink({ href, label }: { href: string; label: string }) {
  return (
    <Link href={href} className="inline-block mb-3 text-sm text-ink-muted hover:text-accent">
      ← {label}
    </Link>
  );
}
