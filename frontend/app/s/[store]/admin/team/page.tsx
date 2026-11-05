import { BackLink } from "@/components/layout/BackLink";
import { InviteStaffForm } from "@/features/admin/InviteStaffForm";
import { getTeam } from "@/features/admin/team-api";
import { removeTeamMemberAction, resendInviteAction } from "@/features/admin/team-actions";
import { requireOwner } from "@/features/auth/session";
import { storePath } from "@/lib/store-path";

export default async function TeamPage({ params, searchParams }: PageProps<"/s/[store]/admin/team">) {
  const [{ store }, { invited, resendFailed }] = await Promise.all([params, searchParams]);
  const session = await requireOwner(store);
  const members = await getTeam(session);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin")} label="Admin" />
      <h1 className="font-display text-2xl font-medium mb-2">Team</h1>
      <p className="text-sm text-ink-muted mb-6 max-w-lg">
        Staff can manage products, categories, stock, orders and the AI assistant. Only you, the owner, can change
        store settings or the team.
      </p>
      {typeof invited === "string" && (
        <p className="text-sm text-success-text mb-4">Invite sent to {invited}. The link expires in 7 days.</p>
      )}
      {resendFailed && <p className="text-sm text-red-600 mb-4">We couldn&apos;t send that invite. Try again shortly.</p>}

      <div className="divide-y border rounded-lg mb-8">
        {members.map((member) => (
          <div key={member.id} className="p-4 flex items-center gap-4">
            <div className="flex-1 min-w-0">
              <p className="font-medium truncate">{member.email}</p>
              <p className="text-sm text-ink-muted">
                {member.role}
                {member.status === "Invited" && (
                  <span className="ml-2 text-xs border rounded px-1.5 py-0.5">Invite pending</span>
                )}
              </p>
            </div>
            {member.status === "Invited" && (
              <form action={resendInviteAction.bind(null, store)}>
                <input type="hidden" name="email" value={member.email} />
                <button type="submit" className="text-sm font-medium text-ink hover:text-accent">
                  Resend
                </button>
              </form>
            )}
            {member.role !== "Owner" && (
              <form action={removeTeamMemberAction.bind(null, store)}>
                <input type="hidden" name="id" value={member.id} />
                <button type="submit" className="text-sm text-gray-500 hover:text-red-600">
                  {member.status === "Invited" ? "Cancel invite" : "Remove"}
                </button>
              </form>
            )}
          </div>
        ))}
      </div>

      <h2 className="font-medium mb-2">Invite staff</h2>
      <InviteStaffForm />
    </main>
  );
}
