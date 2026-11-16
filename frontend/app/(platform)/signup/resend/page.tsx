import type { Metadata } from "next";
import { ResendVerificationForm } from "@/features/signup/ResendVerificationForm";

export const metadata: Metadata = {
  title: "Resend confirmation · Silvano Commerce",
};

export default function ResendVerificationPage() {
  return (
    <main className="flex-1 max-w-6xl mx-auto px-6 md:px-12 py-12 w-full">
      <h1 className="font-display text-3xl font-medium mb-2">Get a new confirmation link</h1>
      <p className="text-sm text-ink-muted mb-8 max-w-md">
        Signed up but the email never arrived, or the link expired? Enter your store&apos;s address and the email you
        signed up with, and we&apos;ll send a new link. Unconfirmed stores are removed once their link has expired, so
        if it&apos;s been more than a day you may need to sign up again.
      </p>
      <ResendVerificationForm />
    </main>
  );
}
