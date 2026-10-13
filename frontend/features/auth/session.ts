import "server-only";
import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import { apiFetch } from "@/lib/api-client";
import { AdminIdentity } from "@/types/auth";

export const ADMIN_COOKIE = "silvano-admin-token";

export async function getAdminToken(): Promise<string | undefined> {
  return (await cookies()).get(ADMIN_COOKIE)?.value;
}

/**
 * Authoritative check: asks the backend whether the stored token is still valid.
 * The proxy only checks that a cookie exists (optimistic); this is what actually
 * gates admin pages. The backend independently enforces auth on every admin endpoint.
 */
export async function requireAdmin(): Promise<AdminIdentity> {
  const token = await getAdminToken();
  if (!token) redirect("/admin/login");

  try {
    return await apiFetch<AdminIdentity>("/api/auth/me", {
      cache: "no-store",
      headers: { Authorization: `Bearer ${token}` },
    });
  } catch {
    redirect("/admin/login");
  }
}
