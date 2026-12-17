import { copyFile, mkdir } from "node:fs/promises";

const source = "node_modules/@fontsource/geist";
const target = "public/share-fonts";
await mkdir(target, { recursive: true });
for (const weight of [400, 600]) {
  await copyFile(`${source}/files/geist-latin-${weight}-normal.woff`, `${target}/${weight}.woff`);
}
await copyFile(source + "/LICENSE", target + "/LICENSE.txt");
