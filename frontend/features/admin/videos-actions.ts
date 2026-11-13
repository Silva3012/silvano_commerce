"use server";

import { redirect } from "next/navigation";
import { apiErrorMessage } from "@/lib/api-error";
import { storePath } from "@/lib/store-path";
import { requireAdminToken } from "./require-token";
import { createVideo, deleteVideo, getAdminVideos, reorderVideos, setVideoActive, updateVideo } from "./videos-api";

export interface VideoFormState {
  error?: string;
}

function readInput(formData: FormData) {
  return {
    title: String(formData.get("title") ?? "").trim(),
    url: String(formData.get("url") ?? "").trim(),
  };
}

function backToVideos(store: string): never {
  redirect(storePath(store, "/admin/videos"));
}

export async function createVideoAction(store: string, _prev: VideoFormState, formData: FormData): Promise<VideoFormState> {
  const session = await requireAdminToken(store);
  try {
    await createVideo(session, readInput(formData));
  } catch (err) {
    return { error: apiErrorMessage(err) };
  }
  backToVideos(store);
}

export async function updateVideoAction(store: string, id: string, _prev: VideoFormState, formData: FormData): Promise<VideoFormState> {
  const session = await requireAdminToken(store);
  try {
    await updateVideo(session, id, readInput(formData));
  } catch (err) {
    return { error: apiErrorMessage(err) };
  }
  backToVideos(store);
}

export async function setVideoActiveAction(store: string, formData: FormData): Promise<void> {
  const session = await requireAdminToken(store);
  await setVideoActive(session, String(formData.get("id") ?? ""), formData.get("active") === "true");
  backToVideos(store);
}

export async function deleteVideoAction(store: string, formData: FormData): Promise<void> {
  const session = await requireAdminToken(store);
  await deleteVideo(session, String(formData.get("id") ?? ""));
  backToVideos(store);
}

/** Moves one video up or down a place: reads the current order and saves it with the two neighbours swapped. */
export async function moveVideoAction(store: string, formData: FormData): Promise<void> {
  const session = await requireAdminToken(store);
  const id = String(formData.get("id") ?? "");
  const step = formData.get("direction") === "up" ? -1 : 1;

  const ids = (await getAdminVideos(session)).map((v) => v.id);
  const from = ids.indexOf(id);
  const to = from + step;
  if (from >= 0 && to >= 0 && to < ids.length) {
    [ids[from], ids[to]] = [ids[to], ids[from]];
    await reorderVideos(session, ids);
  }
  backToVideos(store);
}
