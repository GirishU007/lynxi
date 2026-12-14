// src/web/next.config.ts
import path from "node:path";
import type { NextConfig } from "next";

const config: NextConfig = {
  output: "standalone", // one small folder to copy into the container image
  transpilePackages: ["@lynxi/api-client"], // the generated client ships as TypeScript source
  outputFileTracingRoot: path.join(__dirname, "../.."),
  turbopack: { root: path.join(__dirname, "../..") }, // the client lives outside this folder, in src/shared
  devIndicators: false,
  // The dashboard has buttons that change a child's plan, so no other site may show it inside a frame.
  headers: async () => [{ source: "/:path*", headers: [{ key: "X-Frame-Options", value: "DENY" }, { key: "Content-Security-Policy", value: "frame-ancestors 'none'" }, { key: "X-Content-Type-Options", value: "nosniff" }, { key: "Referrer-Policy", value: "no-referrer" }] }],
};

export default config;
