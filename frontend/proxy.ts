import { NextResponse } from "next/server";
import type { NextRequest } from "next/server";

// Admin pages a signed-out person must be able to reach: signing in, and the pages emailed links open.
const PUBLIC_ADMIN_PAGES = ["login", "forgot-password", "reset-password", "accept-invite"];

// Optimistic gate only: redirects cookie-less visitors to their store's login page. It does NOT
// validate the token. Pages call requireAdmin() and the backend enforces [Authorize] plus the
// token's store. The admin cookie is path-scoped to /s/{store}, so it's only present here for the
// store it was issued for.
export function proxy(request: NextRequest) {
  const [, , store, , page] = request.nextUrl.pathname.split("/");
  if (PUBLIC_ADMIN_PAGES.includes(page)) return NextResponse.next();

  if (!request.cookies.has("silvano-admin-token")) {
    return NextResponse.redirect(new URL(`/s/${store}/admin/login`, request.url));
  }
  return NextResponse.next();
}

export const config = {
  matcher: "/s/:store/admin/:path*",
};
