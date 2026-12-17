import { mkdir, readdir, stat } from "node:fs/promises";
import sharp from "sharp";

const out = "public/previews";
const script = await stat(new URL(import.meta.url));
await mkdir(out, { recursive: true });
for (const file of await readdir("public/screens")) {
  if (!file.endsWith(".png")) continue;
  const original = "public/screens/" + file;
  const target = out + "/" + file.slice(0, -4);
  const sourceTime = Math.max(script.mtimeMs, (await stat(original)).mtimeMs);
  if (file === "graph.png") {
    // The homepage hero is visible on first paint, including on narrow screens.
    await sharp(original).resize(570).avif({quality: 52, effort: 5, chromaSubsampling: "4:4:4"})
      .toFile(target + "-small.avif");
  }
  for (const mobile of [true, false]) {
    const preview = target + (mobile ? ".webp" : ".avif");
    const previous = await stat(preview).catch(() => null);
    if (previous && previous.mtimeMs > sourceTime) continue;
    if (mobile) {
      await sharp(original).resize({ width: 570, withoutEnlargement: true })
        .webp({quality: 80, smartSubsample: true}).toFile(preview);
    } else {
      await sharp(original).avif({quality: 67, effort: 3, chromaSubsampling: "4:4:4"}).toFile(preview);
    }
  }
}
