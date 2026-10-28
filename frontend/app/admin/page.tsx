import Link from "next/link";
import { logout } from "@/features/auth/actions";
import { requireAdmin } from "@/features/auth/session";

export default async function AdminPage() {
  const admin = await requireAdmin();

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <div className="flex items-center justify-between mb-6">
        <h1 className="text-2xl font-semibold">Admin</h1>
        <form action={logout}>
          <button type="submit" className="text-sm text-gray-600 hover:text-gray-900">
            Sign out ({admin.email})
          </button>
        </form>
      </div>

      <div className="flex gap-4 mb-6">
        <Link href="/admin/products" className="border rounded-md px-4 py-2 text-sm hover:border-gray-400">
          Manage products
        </Link>
        <Link href="/admin/categories" className="border rounded-md px-4 py-2 text-sm hover:border-gray-400">
          Manage categories
        </Link>
        <Link href="/admin/inventory" className="border rounded-md px-4 py-2 text-sm hover:border-gray-400">
          Manage inventory
        </Link>
        <Link href="/admin/orders" className="border rounded-md px-4 py-2 text-sm hover:border-gray-400">
          Manage orders
        </Link>
        <Link href="/admin/ai" className="border rounded-md px-4 py-2 text-sm hover:border-gray-400">
          AI assistant
        </Link>
      </div>
    </main>
  );
}
