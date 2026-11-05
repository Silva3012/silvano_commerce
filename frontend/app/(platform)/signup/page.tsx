import type { Metadata } from "next";
import { SignupForm } from "@/features/signup/SignupForm";

export const metadata: Metadata = {
  title: "Create your store · Silvano Commerce",
};

export default function SignupPage() {
  return (
    <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-12 w-full">
      <h1 className="font-display text-3xl font-medium mb-2">Create your store</h1>
      <p className="text-sm text-ink-muted mb-8 max-w-md">
        You&apos;ll be the store&apos;s owner. We&apos;ll email you a link to confirm your address before the store opens.
      </p>
      <SignupForm />
    </main>
  );
}
