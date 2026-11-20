import { FulfilmentMethod, FulfilmentStatus } from "@/types/order";

/** The words for a fulfilment step, which depend on how the order arrives (same as the API's FulfilmentStatusRules.Label). */
export function fulfilmentLabel(status: FulfilmentStatus, method: FulfilmentMethod | null | undefined): string {
  switch (status) {
    case "Unfulfilled":
      return "Being prepared";
    case "ReadyForCollection":
      return "Ready for collection";
    case "Shipped":
      return "On its way";
    case "Delivered":
      return method === "Collection" ? "Collected" : "Delivered";
  }
}
