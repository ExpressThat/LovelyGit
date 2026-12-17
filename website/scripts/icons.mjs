import { copyFile, mkdir, writeFile } from "node:fs/promises";
import { contours } from "d3-contour";
import sharp from "sharp";

const original = "../LovelyGit/Assets/LovelyGit.png";
const icons = "public/icons";
const tile = "#f3f7ff";
await mkdir(icons, { recursive: true });
await copyFile("../LovelyGit/Assets/LovelyGit.ico", "public/favicon.ico");
await copyFile("../LovelyGit/Frontend/public/favicon.png", icons + "/icon-32.png");

// Keep the full desktop artwork. Only remove the empty margin before sizing.
const mark = await sharp(original).trim({ threshold: 3 }).png().toBuffer();
function resize(width, inset = 0, background = "transparent") {
  const height = width;
  const padding = Math.round(inset * width);
  return sharp(mark)
    .resize(width - padding * 2, height - padding * 2, { fit: "contain", background })
    .extend({ top: padding, bottom: padding, left: padding, right: padding, background })
    .png();
}

for (const size of [16, 48, 96, 192, 512]) {
  await resize(size).toFile(`${icons}/icon-${size}.png`);
}
for (const size of [192, 512]) {
  // Preserve the app's original safe area for circular and squircle masks.
  await sharp(original).resize(size).flatten({ background: tile }).toFile(`${icons}/maskable-${size}.png`);
}
for (const size of [120, 152, 167, 180]) {
  const file = size === 180 ? "public/apple-touch-icon.png" : `${icons}/apple-touch-icon-${size}.png`;
  await resize(size, 0.1, tile).flatten({ background: tile }).toFile(file);
}
// In the 512px master the lower branches flow directly into the letters.
// End them at the two outer nodes and round the stem above the wordmark.
const symbolMask = Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="512" height="512">
  <path d="M0 0H512V263H382a28 28 0 0 1-56 0H284V316H270a15 15 0 0 1-30 0H220V270H189a28 28 0 0 1-56 0H0Z"/>
</svg>`);
const symbol = await resize(512).composite([{ input: symbolMask, blend: "dest-in" }]).toBuffer();
await sharp(symbol).extract({ left: 40, top: 0, width: 432, height: 336 })
  .resize(144).toFile(icons + "/brand.png");

for (const size of [70, 150, 310]) {
  await resize(size, 0.1).toFile(`${icons}/tile-${size}.png`);
}

// The app has a raster master. Embed it to preserve the original gradient and shading.
const png = await resize(192).toBuffer();
await writeFile("public/favicon.svg",
  `<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 192 192">
  <image width="192" height="192" xlink:href="data:image/png;base64,${png.toString("base64")}"/>
</svg>
`);

// Safari's pinned-tab mask is a single solid silhouette with transparent cutouts.
const size = 192;
const alpha = await resize(size).extractChannel("alpha").raw().toBuffer();
const shape = contours().size([size, size]).contour(alpha, 128);
const paths = shape.coordinates.flat().map(ring =>
  "M" + ring.map(([x,y]) => [x.toFixed(1), y.toFixed(1)].join(",")).join(" ") + "Z"
);
await writeFile(icons + "/pinned.svg",
  `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 192 192">
  <path fill="black" fill-rule="evenodd" d="${paths.join("\n")}"/>
</svg>
`);
