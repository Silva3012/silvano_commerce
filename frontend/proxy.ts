import { NextResponse } from "next/server";
import type { NextRequest } from "next/server";

// Optimistic gate only: redirects cookie-less visitors to the login page. It does NOT
// validate the token. Pages call requireAdmin() and the backend enforces [Authorize].
export function proxy(request: NextRequest) {
  const { pathname } = request.nextUrl;
  if (pathname === "/admin/login") return NextResponse.next();

  if (!request.cookies.has("silvano-admin-token")) {
    return NextResponse.redirect(new URL("/admin/login", request.url));
  }
  return NextResponse.next();
}

export const config = {
  matcher: "/admin/:path*",
};
