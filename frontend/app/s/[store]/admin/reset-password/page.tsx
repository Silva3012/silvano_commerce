import { BackLink } from "@/components/layout/BackLink";
import { resetPasswordAction } from "@/features/auth/actions";
import { SetPasswordForm } from "@/features/auth/SetPasswordForm";
import { storePath } from "@/lib/store-path";

// The emailed link only opens this form; nothing happens until it's submitted, so an email
// scanner that pre-fetches the link can't use the token up.
export default async function ResetPasswordPage({ params, searchParams }: PageProps<"/s/[store]/admin/reset-password">) {
  const [{ store }, { token }] = await Promise.all([params, searchParams]);
  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin/login")} label="Back to sign in" />
      <h1 className="font-display text-2xl font-medium mb-6">Choose a new password</h1>
      {typeof token === "string" && token ? (
        <SetPasswordForm action={resetPasswordAction.bind(null, store, token)} submitLabel="Save new password" />
      ) : (
        <p className="text-sm text-ink-muted">This link is missing its code. Open it from the email again.</p>
      )}
    </main>
  );
}
