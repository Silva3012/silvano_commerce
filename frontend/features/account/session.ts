import "server-only";
import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import { apiFetch } from "@/lib/api-client";
import { storePath } from "@/lib/store-path";
import { LoginResponse } from "@/types/auth";
import { CustomerProfile } from "@/types/customer";

/** Separate from the admin cookie: a shopper and a staff member can be signed in side by side. */
export const CUSTOMER_COOKIE = "silvano-customer-token";

export async function getCustomerToken(): Promise<string | undefined> {
  return (await cookies()).get(CUSTOMER_COOKIE)?.value;
}

/** The signed-in shopper for this store, or null (no cookie, expired, or no longer valid). */
export async function getCustomer(store: string): Promise<CustomerProfile | null> {
  const token = await getCustomerToken();
  if (!token) return null;
  try {
    return await apiFetch<CustomerProfile>(store, "/api/account/me", { headers: { Authorization: `Bearer ${token}` } });
  } catch {
    return null;
  }
}

export async function requireCustomer(store: string): Promise<CustomerProfile & { token: string }> {
  const token = await getCustomerToken();
  const customer = await getCustomer(store);
  if (!token || !customer) redirect(storePath(store, "/account/login"));
  return { ...customer, token };
}

/** Path-scoped to /s/{store}, like the admin cookie, so accounts in different stores never mix. */
export async function startCustomerSession(store: string, login: LoginResponse): Promise<void> {
  (await cookies()).set(CUSTOMER_COOKIE, login.accessToken, {
    httpOnly: true,
    secure: process.env.NODE_ENV === "production",
    sameSite: "lax",
    path: storePath(store),
    expires: new Date(login.expiresAt),
  });
}

export async function endCustomerSession(store: string): Promise<void> {
  (await cookies()).delete({ name: CUSTOMER_COOKIE, path: storePath(store) });
}
