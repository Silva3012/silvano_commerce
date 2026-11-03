import Link from "next/link";
import { logout } from "@/features/auth/actions";
import { requireAdmin } from "@/features/auth/session";

export default async function AdminPage() {
  const admin = await requireAdmin();

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <div className="flex items-center justify-between mb-6">
        <h1 className="font-display text-2xl font-medium">Admin</h1>
        <form action={logout}>
          <button type="submit" className="text-sm text-ink-muted hover:text-accent">
            Sign out ({admin.email})
          </button>
        </form>
      </div>

      <div className="flex gap-4 flex-wrap mb-6">
        <Link href="/admin/products" className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
          Manage products
        </Link>
        <Link href="/admin/categories" className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
          Manage categories
        </Link>
        <Link href="/admin/inventory" className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
          Manage inventory
        </Link>
        <Link href="/admin/orders" className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
          Manage orders
        </Link>
        <Link href="/admin/ai" className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
          AI assistant
        </Link>
        <Link href="/admin/settings" className="border border-border rounded-lg px-4 py-2 text-sm font-medium">
          Store settings
        </Link>
      </div>
    </main>
  );
}
