import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // Self-contained build output for a minimal production Docker image.
  output: "standalone",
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
