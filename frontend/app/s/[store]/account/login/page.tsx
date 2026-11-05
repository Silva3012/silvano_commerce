import Link from "next/link";
import { customerLoginAction } from "@/features/account/actions";
import { LoginForm } from "@/features/auth/LoginForm";
import { storePath } from "@/lib/store-path";

export default async function CustomerLoginPage({ params, searchParams }: PageProps<"/s/[store]/account/login">) {
  const [{ store }, { reset }] = await Promise.all([params, searchParams]);
  return (
    <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-12 w-full">
      <h1 className="font-display text-2xl font-medium mb-2">Sign in</h1>
      <p className="text-sm text-ink-muted mb-6 max-w-sm">See your orders and check out faster. You can still check out as a guest.</p>
      {reset && <p className="text-sm text-success-text mb-4">Password updated. Sign in with your new password.</p>}
      <LoginForm action={customerLoginAction.bind(null, store)} />
      <div className="flex flex-col gap-2 mt-4 text-sm">
        <Link href={storePath(store, "/account/forgot-password")} className="text-ink-muted hover:text-accent">
          Forgot your password?
        </Link>
        <span className="text-ink-muted">
          New here?{" "}
          <Link href={storePath(store, "/account/register")} className="font-medium text-ink hover:text-accent">
            Create an account
          </Link>
        </span>
      </div>
    </main>
  );
}
