import { BackLink } from "@/components/layout/BackLink";
import { customerResetPasswordAction } from "@/features/account/actions";
import { SetPasswordForm } from "@/features/auth/SetPasswordForm";
import { storePath } from "@/lib/store-path";

export default async function CustomerResetPasswordPage({ params, searchParams }: PageProps<"/s/[store]/account/reset-password">) {
  const [{ store }, { token }] = await Promise.all([params, searchParams]);
  return (
    <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-12 w-full">
      <BackLink href={storePath(store, "/account/login")} label="Back to sign in" />
      <h1 className="font-display text-2xl font-medium mb-6">Choose a new password</h1>
      {typeof token === "string" && token ? (
        <SetPasswordForm action={customerResetPasswordAction.bind(null, store, token)} submitLabel="Save new password" />
      ) : (
        <p className="text-sm text-ink-muted">This link is missing its code. Open it from the email again.</p>
      )}
    </main>
  );
}
