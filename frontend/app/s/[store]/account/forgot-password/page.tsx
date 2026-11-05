import { BackLink } from "@/components/layout/BackLink";
import { customerForgotPasswordAction } from "@/features/account/actions";
import { ForgotPasswordForm } from "@/features/auth/ForgotPasswordForm";
import { storePath } from "@/lib/store-path";

export default async function CustomerForgotPasswordPage({ params }: PageProps<"/s/[store]/account/forgot-password">) {
  const { store } = await params;
  return (
    <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-12 w-full">
      <BackLink href={storePath(store, "/account/login")} label="Back to sign in" />
      <h1 className="font-display text-2xl font-medium mb-2">Forgot your password?</h1>
      <p className="text-sm text-ink-muted mb-6 max-w-sm">
        Enter your account&apos;s email and we&apos;ll send you a reset link.
      </p>
      <ForgotPasswordForm action={customerForgotPasswordAction.bind(null, store)} />
    </main>
  );
}
