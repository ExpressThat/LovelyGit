import type { NextConfig } from "next";
import { widths, quality } from "./src/lib/screens";

const config: NextConfig = {
  turbopack: {
    rules: {
      "*.md": { loaders: ["./scripts/markdown-loader.cjs"], as: "*.js" },
    },
  },
  poweredByHeader: false,
  images: {
    localPatterns: [{ pathname: "/screens/*.png", search: "" }],
    deviceSizes: widths,
    imageSizes: [],
    qualities: [quality],
  },
  async redirects() {
    return [{
      source: "/:path*",
      has: [{ type: "host", value: "(?:www[.]lovelygit[.]com|(?:www[.])?lovelygit[.](?:net|org))" }],
      destination: "https://lovelygit.com/:path*",
      permanent: true,
    }];
  },
};
export default config;
