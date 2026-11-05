import "server-only";
import { requireAdmin } from "@/features/auth/session";
import { AdminSession } from "@/types/auth";

export async function requireAdminToken(store: string): Promise<AdminSession> {
  const { token } = await requireAdmin(store);
  return { store, token };
}
