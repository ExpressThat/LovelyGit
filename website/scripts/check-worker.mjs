import { cpSync, statSync } from "node:fs";

// OpenNext copies public/ separately from Next's generated output.
cpSync(".next/public", ".open-next/assets", { recursive: true, force: false, errorOnExist: true });

// Wrangler's OpenNext deploy step loads the compiled edge config before uploading.
for (const path of [
  ".open-next/.build/open-next.config.edge.mjs",
  ".open-next/worker.js",
  ".open-next/assets/llms.txt",
  ".open-next/assets/llms-full.txt",
  ".open-next/assets/_headers",
  ".open-next/assets/favicon.ico",
  ".open-next/assets/previews/graph-small.avif",
  ".open-next/assets/share-fonts/600.woff",
]) {
  const file = statSync(path, { throwIfNoEntry: false });
  if (!file?.isFile() || !file.size) {
    throw new Error(`Missing Worker output at ${path}. Run npm run build from website/.`);
  }
}
console.log("OpenNext configuration, Worker and static assets verified.");
