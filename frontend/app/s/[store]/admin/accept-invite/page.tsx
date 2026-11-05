import { acceptInviteAction } from "@/features/auth/actions";
import { SetPasswordForm } from "@/features/auth/SetPasswordForm";
import { getStoreSettings } from "@/features/store-settings/api";

// Like reset-password: the link opens a form, and only submitting it uses the invite.
export default async function AcceptInvitePage({ params, searchParams }: PageProps<"/s/[store]/admin/accept-invite">) {
  const [{ store }, { token }] = await Promise.all([params, searchParams]);
  const settings = await getStoreSettings(store).catch(() => null);
  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <h1 className="font-display text-2xl font-medium mb-2">Join {settings?.storeName ?? "the team"}</h1>
      <p className="text-sm text-ink-muted mb-6 max-w-sm">
        Choose a password to accept your invite. You&apos;ll be signed in straight away.
      </p>
      {typeof token === "string" && token ? (
        <SetPasswordForm action={acceptInviteAction.bind(null, store, token)} submitLabel="Accept invite" />
      ) : (
        <p className="text-sm text-ink-muted">This link is missing its code. Open it from the email again.</p>
      )}
    </main>
  );
}
