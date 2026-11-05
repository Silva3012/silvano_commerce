"use client";

import { createContext, useContext } from "react";
import { CustomerProfile } from "@/types/customer";

const CustomerContext = createContext<CustomerProfile | null>(null);

/** The signed-in shopper (read server-side from their cookie by the store layout), or null for guests. */
export function CustomerProvider({ customer, children }: { customer: CustomerProfile | null; children: React.ReactNode }) {
  return <CustomerContext.Provider value={customer}>{children}</CustomerContext.Provider>;
}

export function useCustomer(): CustomerProfile | null {
  return useContext(CustomerContext);
}
