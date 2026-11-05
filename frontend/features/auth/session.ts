import "server-only";
import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import { apiFetch } from "@/lib/api-client";
import { storePath } from "@/lib/store-path";
import { AdminIdentity, AdminSession, LoginResponse } from "@/types/auth";

export const ADMIN_COOKIE = "silvano-admin-token";

/**
 * The cookie is set with path /s/{store}, so the browser only sends a store's admin token on that
 * store's pages - signing in to one store never leaks a session into another.
 */
export function adminCookiePath(store: string): string {
  return storePath(store);
}

export async function getAdminToken(): Promise<string | undefined> {
  return (await cookies()).get(ADMIN_COOKIE)?.value;
}

/**
 * Authoritative check: asks the backend whether the stored token is still valid for this store.
 * The proxy only checks that a cookie exists (optimistic); this is what actually gates admin
 * pages. The backend independently enforces auth (and the token's store) on every admin endpoint.
 */
export async function requireAdmin(store: string): Promise<AdminIdentity & AdminSession> {
  const loginPath = storePath(store, "/admin/login");
  const token = await getAdminToken();
  if (!token) redirect(loginPath);

  try {
    const identity = await apiFetch<AdminIdentity>(store, "/api/auth/me", {
      cache: "no-store",
      headers: { Authorization: `Bearer ${token}` },
    });
    return { ...identity, store, token };
  } catch {
    redirect(loginPath);
  }
}

/** Owner-only pages (settings, team): staff are sent back to the admin home. */
export async function requireOwner(store: string): Promise<AdminIdentity & AdminSession> {
  const admin = await requireAdmin(store);
  if (admin.role !== "Owner") redirect(storePath(store, "/admin"));
  return admin;
}

/**
 * Stores a signed-in session for one store: an httpOnly cookie scoped to that store's path. Used by
 * sign-in, store verification and accepting a staff invite.
 */
export async function startAdminSession(store: string, login: LoginResponse): Promise<void> {
  (await cookies()).set(ADMIN_COOKIE, login.accessToken, {
    httpOnly: true,
    secure: process.env.NODE_ENV === "production",
    sameSite: "lax",
    path: adminCookiePath(store),
    expires: new Date(login.expiresAt),
  });
}
