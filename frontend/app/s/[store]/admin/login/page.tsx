import { LoginForm } from "@/features/auth/LoginForm";
import { BackLink } from "@/components/layout/BackLink";
import { storePath } from "@/lib/store-path";

export default async function AdminLoginPage({ params }: PageProps<"/s/[store]/admin/login">) {
  const { store } = await params;
  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/")} label="Back to store" />
      <h1 className="font-display text-2xl font-medium mb-6">Admin sign in</h1>
      <LoginForm />
    </main>
  );
}
