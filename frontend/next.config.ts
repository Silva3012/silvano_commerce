import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // Self-contained build output for a minimal production Docker image.
  output: "standalone",
};

export default nextConfig;
