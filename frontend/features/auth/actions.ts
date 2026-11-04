"use server";

import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import { apiFetch } from "@/lib/api-client";
import { LoginResponse } from "@/types/auth";
import { storePath } from "@/lib/store-path";
import { ADMIN_COOKIE, adminCookiePath } from "./session";

export interface LoginState {
  error?: string;
}

export async function login(store: string, _prev: LoginState, formData: FormData): Promise<LoginState> {
  const email = String(formData.get("email") ?? "").trim();
  const password = String(formData.get("password") ?? "");

  if (!email || !password) {
    return { error: "Email and password are required." };
  }

  let result: LoginResponse;
  try {
    result = await apiFetch<LoginResponse>(store, "/api/auth/login", {
      method: "POST",
      body: JSON.stringify({ email, password }),
    });
  } catch (err) {
    const message = err instanceof Error ? err.message : "";
    return {
      error: message.startsWith("API error 401")
        ? "Invalid email or password."
        : "Could not sign in. Please try again.",
    };
  }

  (await cookies()).set(ADMIN_COOKIE, result.accessToken, {
    httpOnly: true,
    secure: process.env.NODE_ENV === "production",
    sameSite: "lax",
    path: adminCookiePath(store),
    expires: new Date(result.expiresAt),
  });

  redirect(storePath(store, "/admin"));
}

export async function logout(store: string): Promise<void> {
  (await cookies()).delete({ name: ADMIN_COOKIE, path: adminCookiePath(store) });
  redirect(storePath(store, "/admin/login"));
}
