"use server";

import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import { apiFetch } from "@/lib/api-client";
import { LoginResponse } from "@/types/auth";
import { storePath } from "@/lib/store-path";
import { apiErrorMessage } from "@/lib/api-error";
import { ADMIN_COOKIE, adminCookiePath, startAdminSession } from "./session";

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

  await startAdminSession(store, result);

  redirect(storePath(store, "/admin"));
}

export async function logout(store: string): Promise<void> {
  (await cookies()).delete({ name: ADMIN_COOKIE, path: adminCookiePath(store) });
  redirect(storePath(store, "/admin/login"));
}

export interface AccountFormState {
  error?: string;
  done?: boolean;
}

function readPasswords(formData: FormData): { password: string; error?: string } {
  const password = String(formData.get("password") ?? "");
  const confirm = String(formData.get("confirmPassword") ?? "");
  if (password.length < 8) return { password, error: "Password must be at least 8 characters." };
  if (password !== confirm) return { password, error: "The passwords don't match." };
  return { password };
}

/** Always reports success: whether the address has an account is never revealed. */
export async function forgotPasswordAction(store: string, _prev: AccountFormState, formData: FormData): Promise<AccountFormState> {
  const email = String(formData.get("email") ?? "").trim();
  if (!email) return { error: "Enter your email address." };
  try {
    await apiFetch<void>(store, "/api/auth/forgot-password", { method: "POST", body: JSON.stringify({ email }) });
  } catch (err) {
    return { error: apiErrorMessage(err) };
  }
  return { done: true };
}

export async function resetPasswordAction(
  store: string,
  token: string,
  _prev: AccountFormState,
  formData: FormData
): Promise<AccountFormState> {
  const { password, error } = readPasswords(formData);
  if (error) return { error };
  try {
    await apiFetch<void>(store, "/api/auth/reset-password", { method: "POST", body: JSON.stringify({ token, password }) });
  } catch (err) {
    return { error: apiErrorMessage(err) };
  }
  redirect(storePath(store, "/admin/login?reset=1"));
}

export async function acceptInviteAction(
  store: string,
  token: string,
  _prev: AccountFormState,
  formData: FormData
): Promise<AccountFormState> {
  const { password, error } = readPasswords(formData);
  if (error) return { error };
  let result: LoginResponse;
  try {
    result = await apiFetch<LoginResponse>(store, "/api/auth/accept-invite", {
      method: "POST",
      body: JSON.stringify({ token, password }),
    });
  } catch (err) {
    return { error: apiErrorMessage(err) };
  }
  await startAdminSession(store, result);
  redirect(storePath(store, "/admin"));
}
