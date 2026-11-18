import { Product } from "./product";

/** A named group of products sold together, with an optional date and place: an event, a launch, a collection. */
export interface Drop {
  id: string;
  name: string;
  description: string | null;
  /** UTC ISO time, or null for an undated drop. */
  startsAt: string | null;
  location: string | null;
  /** In admin, all its products, hidden ones included; on the storefront list, only those on sale. */
  productCount: number;
  /** On the storefront list: a photo of one of its products, for its card. */
  imageUrl?: string | null;
}

export interface DropDetail {
  drop: Drop;
  products: Product[];
}

/** Someone with a completed order for one of the drop's products. */
export interface DropBuyer {
  customerId: string;
  name: string;
  email: string;
  orderCount: number;
  /** Spent on the drop's products only. */
  spent: number;
  lastOrderAt: string;
  marketingConsentAt: string | null;
}

/** The drop a product is part of, as its page shows it. */
export interface ProductDrop {
  id: string;
  name: string;
  startsAt: string | null;
  location: string | null;
}
