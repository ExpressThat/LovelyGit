import { defineCloudflareConfig } from "@opennextjs/cloudflare";

export default {
  ...defineCloudflareConfig(),
  // The default npm run build now starts OpenNext, so avoid calling it recursively.
  buildCommand: "npm run build:next",
};
