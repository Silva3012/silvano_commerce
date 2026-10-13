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
      <p className="text-gray-600">
        Signed in as an administrator. Product, inventory and order management arrive in the
        next slices.
      </p>
    </main>
  );
}
