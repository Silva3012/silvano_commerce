import { BackLink } from "@/components/layout/BackLink";
import { forgotPasswordAction } from "@/features/auth/actions";
import { ForgotPasswordForm } from "@/features/auth/ForgotPasswordForm";
import { storePath } from "@/lib/store-path";

export default async function ForgotPasswordPage({ params }: PageProps<"/s/[store]/admin/forgot-password">) {
  const { store } = await params;
  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin/login")} label="Back to sign in" />
      <h1 className="font-display text-2xl font-medium mb-2">Forgot your password?</h1>
      <p className="text-sm text-ink-muted mb-6 max-w-sm">
        Enter the email you sign in with and we&apos;ll send you a reset link.
      </p>
      <ForgotPasswordForm action={forgotPasswordAction.bind(null, store)} />
    </main>
  );
}
