"use client";

import { useStore } from "@/lib/use-store";
import { useActionState } from "react";
import { uploadProductImageAction, removeProductImageAction, FormState } from "./actions";

export function ProductImageUpload({
  productId,
  imageUrl,
}: {
  productId: string;
  imageUrl: string | null;
}) {
  const store = useStore();
  const [state, formAction, pending] = useActionState<FormState, FormData>(
    uploadProductImageAction.bind(null, store, productId),
    {}
  );

  return (
    <div className="flex flex-col gap-3 max-w-lg">
      {imageUrl ? (
        <div className="flex items-start gap-4">
          {/* eslint-disable-next-line @next/next/no-img-element -- remote blob storage URL, not a local/optimizable asset */}
          <img src={imageUrl} alt="" className="w-28 aspect-[4/5] rounded object-cover border" />
          <form action={removeProductImageAction.bind(null, store)}>
            <input type="hidden" name="productId" value={productId} />
            <button type="submit" className="text-sm text-gray-500 hover:text-red-600">
              Remove image
            </button>
          </form>
        </div>
      ) : (
        <p className="text-sm text-gray-500">No image yet.</p>
      )}

      <form action={formAction} className="flex items-center gap-3">
        <input name="file" type="file" accept="image/jpeg,image/png,image/webp" required />
        <button
          type="submit"
          disabled={pending}
          className="bg-black text-white rounded px-3 py-1.5 text-sm disabled:opacity-50"
        >
          {pending ? "Uploading…" : "Upload"}
        </button>
      </form>
      {state.error && (
        <p role="alert" className="text-sm text-red-600">
          {state.error}
        </p>
      )}
    </div>
  );
}
