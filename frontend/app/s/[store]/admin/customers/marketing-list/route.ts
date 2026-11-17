import { getMarketingListCsv } from "@/features/admin/customers-api";
import { requireOwner } from "@/features/auth/session";

/**
 * Downloads the marketing list (customers who agreed to marketing) as a CSV. A route handler rather than a link to the
 * API, because the owner's token lives in an httpOnly cookie the browser can't attach to an API call itself.
 */
export async function GET(_request: Request, { params }: RouteContext<"/s/[store]/admin/customers/marketing-list">) {
  const { store } = await params;
  const session = await requireOwner(store);
  const csv = await getMarketingListCsv(session);
  const date = new Date().toISOString().slice(0, 10);

  // Reading the API's response as text drops its byte order mark; put it back so Excel shows accented names correctly.
  return new Response(`﻿${csv.replace(/^﻿/, "")}`, {
    headers: {
      "Content-Type": "text/csv; charset=utf-8",
      "Content-Disposition": `attachment; filename="${store}-marketing-list-${date}.csv"`,
      "Cache-Control": "no-store",
    },
  });
}
