import { redirect } from "next/navigation";
import { DEFAULT_STORE, storePath } from "@/lib/store-path";

// Until the platform has its own landing page (store signup), the root goes to the default store.
export default function RootPage() {
  redirect(storePath(DEFAULT_STORE));
}
