"use server";

import { redirect } from "next/navigation";
import { startAdminSession } from "@/features/auth/session";
import { platformFetch } from "@/lib/api-client";
import { apiErrorMessage } from "@/lib/api-error";
import { storePath } from "@/lib/store-path";
import { LoginResponse } from "@/types/auth";

export interface SlugAvailability {
  available: boolean;
  reason: string | null;
}

export async function checkSlugAction(slug: string): Promise<SlugAvailability> {
  try {
    return await platformFetch<SlugAvailability>(`/api/stores/slug-availability/${encodeURIComponent(slug)}`);
  } catch {
    // Not knowing isn't a reason to block typing; the signup itself re-checks.
    return { available: true, reason: null };
  }
}

export interface SignupState {
  error?: string;
  sentTo?: string;
}

export async function signupAction(_prev: SignupState, formData: FormData): Promise<SignupState> {
  const field = (name: string) => String(formData.get(name) ?? "").trim();
  const storeName = field("storeName");
  const slug = field("slug");
  const email = field("email");
  const password = String(formData.get("password") ?? "");
  if (!storeName || !slug || !email) return { error: "Fill in every field." };
  if (password.length < 8) return { error: "Password must be at least 8 characters." };

  try {
    await platformFetch("/api/stores", {
      method: "POST",
      body: JSON.stringify({ storeName, slug, email, password }),
    });
  } catch (err) {
    return { error: apiErrorMessage(err, "We couldn't create your store. Please try again.") };
  }
  return { sentTo: email };
}

export interface VerifyState {
  error?: string;
}

/** Opens the store, signs the owner in for it, and takes them to their admin. */
export async function verifyStoreAction(token: string): Promise<VerifyState> {
  let verified: { slug: string; login: LoginResponse };
  try {
    verified = await platformFetch("/api/stores/verify", { method: "POST", body: JSON.stringify({ token }) });
  } catch (err) {
    return { error: apiErrorMessage(err, "We couldn't open your store. Please try again.") };
  }
  await startAdminSession(verified.slug, verified.login);
  redirect(storePath(verified.slug, "/admin"));
}
