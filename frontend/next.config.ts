import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // Self-contained build output for a minimal production Docker image.
  output: "standalone",
  images: {
    // Product photos live in Azure Blob Storage (Azurite locally). The optimizer serves each one as a
    // WebP sized for where it's shown, instead of the full upload.
    remotePatterns: [
      { protocol: "https", hostname: "**.blob.core.windows.net", pathname: "/product-images/**" },
      { protocol: "http", hostname: "localhost", port: "10000", pathname: "/devstoreaccount1/product-images/**" },
      // Thumbnails of the YouTube videos stores add to their storefront (the videos themselves stay on YouTube).
      { protocol: "https", hostname: "i.ytimg.com", pathname: "/vi/**" },
    ],
    // Photo URLs never change content (each upload gets a new name), so resized copies can be kept a month.
    minimumCacheTTL: 2678400,
    // The local Docker build sets this: there the optimizer runs inside the frontend container, where
    // Azurite's browser-facing address (localhost:10000) isn't reachable. The photos are then served as-is.
    unoptimized: process.env.NEXT_IMAGE_UNOPTIMIZED === "true",
    // Next.js refuses to optimize images on private addresses (an SSRF guard), which includes local Azurite.
    // Allowed only under `next dev`; production builds keep the guard (Azure Blob Storage is public anyway).
    dangerouslyAllowLocalIP: process.env.NODE_ENV === "development",
  },
  experimental: {
    // Server Actions default to a 1 MB request body limit, which the image-upload action
    // (file passed through FormData, not a direct browser->API request) hits immediately.
    // Matches the backend's own [RequestSizeLimit(5_000_000)] on POST /api/products/{id}/image.
    serverActions: {
      bodySizeLimit: "5mb",
    },
  },
};

export default nextConfig;
