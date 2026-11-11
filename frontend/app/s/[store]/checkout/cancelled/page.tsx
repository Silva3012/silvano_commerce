import { notFound } from "next/navigation";
import { CheckoutCancelled } from "@/features/payments/CheckoutCancelled";

export default async function CheckoutCancelledPage({ searchParams }: PageProps<"/s/[store]/checkout/cancelled">) {
  const { order } = await searchParams;
  if (typeof order !== "string" || !order) notFound();
  return <CheckoutCancelled orderId={order} />;
}
