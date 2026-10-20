import "server-only";
import { redirect } from "next/navigation";
import { getAdminToken, requireAdmin } from "@/features/auth/session";

export async function requireAdminToken(): Promise<string> {
  await requireAdmin();
  const token = await getAdminToken();
  if (!token) redirect("/admin/login");
  return token;
}
