"use client";

import { useEffect } from "react";
import { useSearchParams } from "next/navigation";
import { rememberChannel } from "./channel";

/** Remembers the ?ch= tag of whichever store page the shopper lands on (see channel.ts). Renders nothing. */
export function ChannelTracker({ store }: { store: string }) {
  const params = useSearchParams();
  const tag = params.get("ch");

  useEffect(() => {
    if (tag) rememberChannel(store, tag);
  }, [store, tag]);

  return null;
}
