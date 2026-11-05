"use client";

import { useParams } from "next/navigation";

/** The current store's slug, for client components rendered under /s/[store]. */
export function useStore(): string {
  const params = useParams<{ store: string }>();
  return params.store;
}
