import { requireAdminToken } from "@/features/admin/require-token";
import { BackLink } from "@/components/layout/BackLink";
import { AdminAssistantForm } from "@/features/admin/AdminAssistantForm";
import { askAdminAssistantAction } from "@/features/admin/actions";
import { storePath } from "@/lib/store-path";

export default async function AdminAiPage({ params }: PageProps<"/s/[store]/admin/ai">) {
  const { store } = await params;
  await requireAdminToken(store);

  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href={storePath(store, "/admin")} label="Admin" />
      <h1 className="text-2xl font-semibold mb-6">AI Assistant</h1>
      <AdminAssistantForm action={askAdminAssistantAction.bind(null, store)} />
    </main>
  );
}
