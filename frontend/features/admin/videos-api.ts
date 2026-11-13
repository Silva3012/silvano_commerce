import { apiFetch } from "@/lib/api-client";
import { AdminSession } from "@/types/auth";
import { StoreVideo } from "@/types/video";

function authHeaders(session: AdminSession) {
  return { Authorization: `Bearer ${session.token}` };
}

export interface VideoInput {
  title: string;
  url: string;
}

/** Every video, inactive ones included, in display order. */
export function getAdminVideos(session: AdminSession): Promise<StoreVideo[]> {
  return apiFetch<StoreVideo[]>(session.store, "/api/store-videos?includeInactive=true", {
    headers: authHeaders(session),
  });
}

export function createVideo(session: AdminSession, input: VideoInput): Promise<StoreVideo> {
  return apiFetch<StoreVideo>(session.store, "/api/store-videos", {
    method: "POST",
    headers: authHeaders(session),
    body: JSON.stringify(input),
  });
}

export function updateVideo(session: AdminSession, id: string, input: VideoInput): Promise<StoreVideo> {
  return apiFetch<StoreVideo>(session.store, `/api/store-videos/${id}`, {
    method: "PUT",
    headers: authHeaders(session),
    body: JSON.stringify(input),
  });
}

export function setVideoActive(session: AdminSession, id: string, active: boolean): Promise<void> {
  return apiFetch<void>(session.store, `/api/store-videos/${id}/${active ? "reactivate" : "deactivate"}`, {
    method: "POST",
    headers: authHeaders(session),
  });
}

export function deleteVideo(session: AdminSession, id: string): Promise<void> {
  return apiFetch<void>(session.store, `/api/store-videos/${id}`, {
    method: "DELETE",
    headers: authHeaders(session),
  });
}

export function reorderVideos(session: AdminSession, videoIds: string[]): Promise<StoreVideo[]> {
  return apiFetch<StoreVideo[]>(session.store, "/api/store-videos/order", {
    method: "PUT",
    headers: authHeaders(session),
    body: JSON.stringify({ videoIds }),
  });
}
