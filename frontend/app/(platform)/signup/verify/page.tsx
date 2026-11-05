import { VerifyStoreForm } from "@/features/signup/VerifyStoreForm";

export default async function VerifyStorePage({ searchParams }: PageProps<"/signup/verify">) {
  const { token } = await searchParams;
  return (
    <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-12 w-full">
      <h1 className="font-display text-3xl font-medium mb-2">Open your store</h1>
      {typeof token === "string" && token ? (
        <>
          <p className="text-sm text-ink-muted mb-6 max-w-md">
            Confirm your email address to open your store. You&apos;ll be signed in and taken to your admin.
          </p>
          <VerifyStoreForm token={token} />
        </>
      ) : (
        <p className="text-sm text-ink-muted">This link is missing its code. Open it from the email again.</p>
      )}
    </main>
  );
}
