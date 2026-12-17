// Only offer widths the OpenNext image endpoint accepts. Keep original PNGs
// available for pixel inspection and as a fallback for a failed transformation.
export const widths = [400, 640, 828, 1080, 1243, 1323, 1403, 1423];
export const quality = 90;
export function fittedImage(src: string) {
  return widths.map(w => `/_next/image?url=${encodeURIComponent(src)}&w=${w}&q=${quality} ${w}w`).join(", ");
}
