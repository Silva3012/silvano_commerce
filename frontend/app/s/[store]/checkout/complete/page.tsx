import { notFound } from "next/navigation";
import { CheckoutComplete } from "@/features/payments/CheckoutComplete";

export default async function CheckoutCompletePage({ searchParams }: PageProps<"/s/[store]/checkout/complete">) {
  const { order } = await searchParams;
  if (typeof order !== "string" || !order) notFound();
  return <CheckoutComplete orderId={order} />;
}
