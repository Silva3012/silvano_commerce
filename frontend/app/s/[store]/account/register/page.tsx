import Link from "next/link";
import { RegisterForm } from "@/features/account/RegisterForm";
import { storePath } from "@/lib/store-path";

export default async function RegisterPage({ params }: PageProps<"/s/[store]/account/register">) {
  const { store } = await params;
  return (
    <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-12 w-full">
      <h1 className="font-display text-2xl font-medium mb-2">Create an account</h1>
      <p className="text-sm text-ink-muted mb-6 max-w-sm">
        We&apos;ll email you a link to choose your password. Any orders you&apos;ve already placed with that email will
        show up in your account.
      </p>
      <RegisterForm />
      <p className="mt-4 text-sm text-ink-muted">
        Already have an account?{" "}
        <Link href={storePath(store, "/account/login")} className="font-medium text-ink hover:text-accent">
          Sign in
        </Link>
      </p>
    </main>
  );
}
