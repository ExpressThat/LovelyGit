import { constants, copyFileSync, mkdirSync, readdirSync, readFileSync, statSync } from "node:fs";
import { dirname, join } from "node:path";

// OpenNext already populated the asset directory. Node 24.22 rejects even
// directory collisions with recursive cpSync and errorOnExist enabled.
const generated = ".next/public";
for (const name of readdirSync(generated, { recursive: true })) {
  const source = join(generated, name);
  if (!statSync(source).isFile()) continue;
  const target = join(".open-next/assets", name);
  mkdirSync(dirname(target), { recursive: true });
  try {
    copyFileSync(source, target, constants.COPYFILE_EXCL);
  } catch (error) {
    // A repeated check is safe only if the two files are identical.
    if (error.code !== "EEXIST" || !readFileSync(source).equals(readFileSync(target))) throw error;
  }
}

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
