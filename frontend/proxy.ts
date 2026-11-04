import { NextResponse } from "next/server";
import type { NextRequest } from "next/server";

// Optimistic gate only: redirects cookie-less visitors to their store's login page. It does NOT
// validate the token. Pages call requireAdmin() and the backend enforces [Authorize] plus the
// token's store. The admin cookie is path-scoped to /s/{store}, so it's only present here for the
// store it was issued for.
export function proxy(request: NextRequest) {
  const { pathname } = request.nextUrl;
  const store = pathname.split("/")[2];
  const loginPath = `/s/${store}/admin/login`;
  if (pathname === loginPath) return NextResponse.next();

  if (!request.cookies.has("silvano-admin-token")) {
    return NextResponse.redirect(new URL(loginPath, request.url));
  }
  return NextResponse.next();
}

export const config = {
  matcher: "/s/:store/admin/:path*",
};
