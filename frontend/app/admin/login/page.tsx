import { LoginForm } from "@/features/auth/LoginForm";
import { BackLink } from "@/components/layout/BackLink";

export default function AdminLoginPage() {
  return (
    <main className="max-w-5xl mx-auto px-8 py-12">
      <BackLink href="/" label="Back to store" />
      <h1 className="font-display text-2xl font-medium mb-6">Admin sign in</h1>
      <LoginForm />
    </main>
  );
}
