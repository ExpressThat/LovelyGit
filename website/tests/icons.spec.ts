import { expect, test, type APIRequestContext } from "@playwright/test";
import { readFile } from "node:fs/promises";
import sharp from "sharp";

async function png(request: APIRequestContext, path: string, width: number, height = width) {
  const response = await request.get(path);
  expect(response.status(), path).toBe(200);
  expect(response.headers()["content-type"]).toContain("image/png");
  const image = await response.body();
  expect(await sharp(image).metadata(), path).toMatchObject({ format: "png", width, height });
  return image;
}

test("the browser uses the original seven-resolution desktop ICO and WebView favicon", async ({request}) => {
  const icon = await request.get("/favicon.ico");
  expect(icon.headers()["content-type"]).toMatch(/^image\/(vnd.microsoft.icon|x-icon)/);
  const bytes = await icon.body();
  expect(bytes.equals(await readFile("../LovelyGit/Assets/LovelyGit.ico"))).toBe(true);
  expect(bytes.readUInt16LE(2)).toBe(1);
  const sizes = Array.from({length: bytes.readUInt16LE(4)}, (_, i) => {
    const start = 6 + 16 * i;
    expect(bytes[start]).toBe(bytes[start+1]);
    expect(bytes.readUInt32LE(start+12) + bytes.readUInt32LE(start+8)).toBeLessThanOrEqual(bytes.length);
    return bytes[start] || 256;
  });
  expect(sizes).toEqual([16,24,32,48,64,128,256]);
  const frontend = await png(request, "/icons/icon-32.png", 32);
  expect(frontend.equals(await readFile("../LovelyGit/Frontend/public/favicon.png"))).toBe(true);
});

test("the page, SVG favicon, Apple icons, mask, Windows tiles and manifest use desktop artwork", async ({request}) => {
  const html = await (await request.get("/")).text();
  const head = html.split("</head>")[0];
  const app = await readFile("../LovelyGit/Assets/LovelyGit.png");
  const mark = await sharp(app).trim({threshold:3}).png().toBuffer();
  const resize = (size:number) => sharp(mark).resize(size,size,{fit:"contain",background:"transparent"});
  expect(html.match(/src="\/icons\/brand\.png"/g)).toHaveLength(2);
  const brand = await png(request, "/icons/brand.png", 144, 112);
  const pixels = await sharp(brand).raw().toBuffer();
  const master = await resize(512).png().toBuffer();
  const reference = await sharp(master).extract({left:40, top:0, width:432, height:336})
    .resize(144).raw().toBuffer();
  // The heart retains the desktop colours and transparency above the branch tips.
  const heart = pixels.subarray(0, 144 * 4 * 82);
  expect(heart.every((value, i) => {
    if (i % 4 === 3) return value === reference[i];
    // Compare visible colour, accounting for rounding along antialiased edges.
    const opacity = pixels[i - i % 4 + 3] / 255;
    return Math.abs(value - reference[i]) * opacity <= 2;
  })).toBe(true);
  // Only the central stem remains below the two round nodes. No lettering or tile.
  const alpha = await sharp(brand).extractChannel("alpha").raw().toBuffer();
  for (const y of [102, 104, 106]) {
    const row = alpha.subarray(y * 144, (y + 1) * 144);
    expect(row[72]).toBeGreaterThan(200);
    expect(row.every((value, x) => (x >= 64 && x < 80) || value === 0)).toBe(true);
  }

  for (const size of [16,32,48,96]) {
    const path = `/icons/icon-${size}.png`;
    expect(head).toContain(`rel="icon" href="${path}" sizes="${size}x${size}"`);
    await png(request, path, size);
  }
  for (const size of [120,152,167,180]) {
    const path = size === 180 ? "/apple-touch-icon.png" : `/icons/apple-touch-icon-${size}.png`;
    expect(head).toContain(`rel="apple-touch-icon" href="${path}"`);
    const image = await png(request, path, size);
    expect((await sharp(image).metadata()).hasAlpha).toBe(false);
  }
  for (const path of ["/favicon.svg", "/icons/pinned.svg"]) {
    const response = await request.get(path);
    expect(response.headers()["content-type"]).toContain("image/svg+xml");
    const svg = await response.text();
    expect(svg).toContain('viewBox="0 0 192 192"');
    if (path === "/favicon.svg") {
      const embedded = Buffer.from(svg.match(/base64,([^"]+)"/)![1],"base64");
      expect((await sharp(embedded).raw().toBuffer()).equals(await resize(192).raw().toBuffer())).toBe(true);
    } else {
      expect(svg).toContain('<path fill="black"');
      expect((await sharp(Buffer.from(svg)).stats()).channels[3].max).toBe(255);
    }
  }
  const xml = await (await request.get("/browserconfig.xml")).text();
  for (const size of [70,150,310]) {
    const path = `/icons/tile-${size}.png`;
    expect(xml).toContain(path);
    await png(request,path,size);
  }
  const manifest = await request.get("/manifest.webmanifest");
  expect(manifest.headers()["content-type"]).toContain("application/manifest+json");
  const data = await manifest.json();
  expect(data.name).toBe("LovelyGit");
  for (const size of [192,512]) {
    for (const purpose of ["any","maskable"]) {
      const src = `/icons/${purpose === "any" ? "icon" : "maskable"}-${size}.png`;
      expect(data.icons).toContainEqual({src, purpose, sizes:`${size}x${size}`, type:"image/png"});
      const image = await png(request,src,size);
      const reference = purpose === "any" ? resize(size) : sharp(app).resize(size).flatten({background:"#f3f7ff"});
      expect((await sharp(image).raw().toBuffer()).equals(await reference.raw().toBuffer())).toBe(true);
    }
  }
});
