import { customerSetPasswordAction } from "@/features/account/actions";
import { SetPasswordForm } from "@/features/auth/SetPasswordForm";

// The emailed link only opens this form; submitting it is what uses the link (scanner-safe).
export default async function CustomerSetPasswordPage({ params, searchParams }: PageProps<"/s/[store]/account/set-password">) {
  const [{ store }, { token }] = await Promise.all([params, searchParams]);
  return (
    <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-12 w-full">
      <h1 className="font-display text-2xl font-medium mb-2">Choose your password</h1>
      <p className="text-sm text-ink-muted mb-6 max-w-sm">This finishes creating your account and signs you in.</p>
      {typeof token === "string" && token ? (
        <SetPasswordForm action={customerSetPasswordAction.bind(null, store, token)} submitLabel="Create account" />
      ) : (
        <p className="text-sm text-ink-muted">This link is missing its code. Open it from the email again.</p>
      )}
    </main>
  );
}
