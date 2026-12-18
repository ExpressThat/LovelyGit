import type { NextConfig } from "next";
import { origin, signalValue } from "./src/lib/site.mjs";
import { widths, quality } from "./src/lib/screens";

const config: NextConfig = {
  turbopack: {
    rules: {
      "*.md": { loaders: ["./scripts/markdown-loader.cjs"], as: "*.js" },
    },
  },
  poweredByHeader: false,
  async headers() {
    return [{source: "/:path*", headers: [{key: "Content-Signal", value: signalValue}]}];
  },
  images: {
    localPatterns: [{ pathname: "/screens/*.png", search: "" }],
    deviceSizes: widths,
    imageSizes: [],
    qualities: [quality],
  },
  async redirects() {
    return [{
      source: "/:path*",
      has: [{ type: "host", value: "(?:lovelygit[.]com|(?:www[.])?lovelygit[.](?:net|org))" }],
      destination: origin + "/:path*",
      permanent: true,
    }];
  },
};
export default config;
