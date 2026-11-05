import Link from "next/link";
import { login } from "@/features/auth/actions";
import { LoginForm } from "@/features/auth/LoginForm";
import { BackLink } from "@/components/layout/BackLink";
import { storePath } from "@/lib/store-path";

export default async function AdminLoginPage({ params, searchParams }: PageProps<"/s/[store]/admin/login">) {
  const [{ store }, { reset }] = await Promise.all([params, searchParams]);
  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/")} label="Back to store" />
      <h1 className="font-display text-2xl font-medium mb-6">Admin sign in</h1>
      {reset && <p className="text-sm text-success-text mb-4">Password updated. Sign in with your new password.</p>}
      <LoginForm action={login.bind(null, store)} />
      <Link
        href={storePath(store, "/admin/forgot-password")}
        className="inline-block mt-4 text-sm text-ink-muted hover:text-accent"
      >
        Forgot your password?
      </Link>
    </main>
  );
}
