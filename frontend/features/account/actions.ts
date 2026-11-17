"use server";

import { redirect } from "next/navigation";
import type { AccountFormState } from "@/features/auth/actions";
import { apiFetch } from "@/lib/api-client";
import { apiErrorMessage } from "@/lib/api-error";
import { storePath } from "@/lib/store-path";
import { LoginResponse } from "@/types/auth";
import { endCustomerSession, getCustomerToken, startCustomerSession } from "./session";

export interface CustomerLoginState {
  error?: string;
}

export async function customerLoginAction(store: string, _prev: CustomerLoginState, formData: FormData): Promise<CustomerLoginState> {
  const email = String(formData.get("email") ?? "").trim();
  const password = String(formData.get("password") ?? "");
  if (!email || !password) return { error: "Email and password are required." };

  let result: LoginResponse;
  try {
    result = await apiFetch<LoginResponse>(store, "/api/account/login", {
      method: "POST",
      body: JSON.stringify({ email, password }),
    });
  } catch (err) {
    const message = err instanceof Error ? err.message : "";
    return { error: message.startsWith("API error 401") ? "Invalid email or password." : "Could not sign in. Please try again." };
  }
  await startCustomerSession(store, result);
  redirect(storePath(store, "/account"));
}

/** The signed-in shopper gives or withdraws consent to news and offers from this store. */
export async function setMarketingConsentAction(store: string, consent: boolean): Promise<void> {
  const token = await getCustomerToken();
  if (!token) redirect(storePath(store, "/account/login"));
  await apiFetch(store, "/api/account/marketing-consent", {
    method: "PUT",
    headers: { Authorization: `Bearer ${token}` },
    body: JSON.stringify({ consent }),
  });
  redirect(storePath(store, `/account?consent=${consent ? "on" : "off"}`));
}

export async function customerLogoutAction(store: string): Promise<void> {
  await endCustomerSession(store);
  redirect(storePath(store, "/"));
}

export interface RegisterState {
  error?: string;
  sentTo?: string;
}

/** Always ends in "check your email": whether the address already has an account is never revealed. */
export async function registerAction(store: string, _prev: RegisterState, formData: FormData): Promise<RegisterState> {
  const name = String(formData.get("name") ?? "").trim();
  const email = String(formData.get("email") ?? "").trim();
  if (!name || !email) return { error: "Enter your name and email." };
  try {
    await apiFetch<void>(store, "/api/account/register", { method: "POST", body: JSON.stringify({ name, email }) });
  } catch (err) {
    return { error: apiErrorMessage(err) };
  }
  return { sentTo: email };
}

function readPasswords(formData: FormData): { password: string; error?: string } {
  const password = String(formData.get("password") ?? "");
  const confirm = String(formData.get("confirmPassword") ?? "");
  if (password.length < 8) return { password, error: "Password must be at least 8 characters." };
  if (password !== confirm) return { password, error: "The passwords don't match." };
  return { password };
}

export async function customerSetPasswordAction(
  store: string,
  token: string,
  _prev: AccountFormState,
  formData: FormData
): Promise<AccountFormState> {
  const { password, error } = readPasswords(formData);
  if (error) return { error };
  let result: LoginResponse;
  try {
    result = await apiFetch<LoginResponse>(store, "/api/account/set-password", {
      method: "POST",
      body: JSON.stringify({ token, password }),
    });
  } catch (err) {
    return { error: apiErrorMessage(err) };
  }
  await startCustomerSession(store, result);
  redirect(storePath(store, "/account"));
}

export async function customerForgotPasswordAction(store: string, _prev: AccountFormState, formData: FormData): Promise<AccountFormState> {
  const email = String(formData.get("email") ?? "").trim();
  if (!email) return { error: "Enter your email address." };
  try {
    await apiFetch<void>(store, "/api/account/forgot-password", { method: "POST", body: JSON.stringify({ email }) });
  } catch (err) {
    return { error: apiErrorMessage(err) };
  }
  return { done: true };
}

export async function customerResetPasswordAction(
  store: string,
  token: string,
  _prev: AccountFormState,
  formData: FormData
): Promise<AccountFormState> {
  const { password, error } = readPasswords(formData);
  if (error) return { error };
  try {
    await apiFetch<void>(store, "/api/account/reset-password", { method: "POST", body: JSON.stringify({ token, password }) });
  } catch (err) {
    return { error: apiErrorMessage(err) };
  }
  redirect(storePath(store, "/account/login?reset=1"));
}
