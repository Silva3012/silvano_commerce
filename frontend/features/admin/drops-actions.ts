"use server";

import { redirect } from "next/navigation";
import { apiErrorMessage } from "@/lib/api-error";
import { fromDateTimeLocal } from "@/lib/drop-time";
import { storePath } from "@/lib/store-path";
import { DropInput, createDrop, deleteDrop, setDropProducts, updateDrop } from "./drops-api";
import { requireAdminToken } from "./require-token";

/** What the form typed, so a refused save can show it again (React resets a form after its action). */
export interface DropFormValues {
  name: string;
  description: string;
  startsAt: string;
  location: string;
}

export interface DropFormState {
  error?: string;
  values?: DropFormValues;
  /** Changes on every refused save, so the form remounts with `values`. */
  attempt?: number;
}

function readValues(formData: FormData): DropFormValues {
  return {
    name: String(formData.get("name") ?? "").trim(),
    description: String(formData.get("description") ?? "").trim(),
    startsAt: String(formData.get("startsAt") ?? "").trim(),
    location: String(formData.get("location") ?? "").trim(),
  };
}

function toInput(values: DropFormValues): DropInput | string {
  const startsAt = values.startsAt ? fromDateTimeLocal(values.startsAt) : null;
  if (values.startsAt && !startsAt) return "Enter the date and time in full, or leave it empty.";
  return {
    name: values.name,
    description: values.description || null,
    startsAt,
    location: values.location || null,
  };
}

function refused(error: string, values: DropFormValues, prev: DropFormState): DropFormState {
  return { error, values, attempt: (prev.attempt ?? 0) + 1 };
}

export async function createDropAction(store: string, prev: DropFormState, formData: FormData): Promise<DropFormState> {
  const session = await requireAdminToken(store);
  const values = readValues(formData);
  const input = toInput(values);
  if (typeof input === "string") return refused(input, values, prev);

  let id: string;
  try {
    id = (await createDrop(session, input)).id;
  } catch (err) {
    return refused(apiErrorMessage(err), values, prev);
  }
  redirect(storePath(store, `/admin/drops/${id}`));
}

export async function updateDropAction(store: string, id: string, prev: DropFormState, formData: FormData): Promise<DropFormState> {
  const session = await requireAdminToken(store);
  const values = readValues(formData);
  const input = toInput(values);
  if (typeof input === "string") return refused(input, values, prev);

  try {
    await updateDrop(session, id, input);
  } catch (err) {
    return refused(apiErrorMessage(err), values, prev);
  }
  redirect(storePath(store, `/admin/drops/${id}?saved=details`));
}

/** Saves which products are in the drop: exactly the ticked ones. */
export async function setDropProductsAction(store: string, id: string, formData: FormData): Promise<void> {
  const session = await requireAdminToken(store);
  const productIds = formData.getAll("productId").map(String);
  await setDropProducts(session, id, productIds);
  redirect(storePath(store, `/admin/drops/${id}?saved=products`));
}

export async function deleteDropAction(store: string, id: string): Promise<void> {
  const session = await requireAdminToken(store);
  await deleteDrop(session, id);
  redirect(storePath(store, "/admin/drops"));
}
