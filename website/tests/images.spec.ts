import { expect, test } from "@playwright/test";
import sharp from "sharp";

test("the Worker fits a local capture to the requested width and rejects unrelated images", async ({ request }) => {
  const endpoint = "/_next/image?url=%2Fscreens%2Fgraph.png&w=640&q=90";
  const response = await request.get(endpoint, { headers: { Accept: "image/webp" } });
  expect(response.status()).toBe(200);
  expect(response.headers()["content-type"]).toContain("image/webp");
  const metadata = await sharp(await response.body()).metadata();
  expect(metadata.width).toBe(640);
  expect(metadata.height).toBe(384);
  for (const invalid of [endpoint.replace("640","643"),endpoint.replace("%2Fscreens%2Fgraph.png","%2Ficon.svg")]) {
    expect((await request.get(invalid)).status()).toBe(400);
  }
});

test("only opening the viewer requests resizing and original size shows the source PNG", async ({page}) => {
  let requests = 0;
  page.on("request", r => { if (r.url().includes("/_next/image?")) requests++; });
  await page.goto("/docs/history");
  expect(requests).toBe(0);
  await page.locator(".image-link").first().click();
  const photo = page.getByRole("dialog").locator("img");
  await expect.poll(() => photo.evaluate((node: HTMLImageElement) => node.currentSrc)).toContain("/_next/image?");
  await expect.poll(() => photo.evaluate((node: HTMLImageElement) => node.naturalWidth)).toBeGreaterThan(0);
  await page.getByRole("button", {name:"View at original size"}).click();
  await expect.poll(() => photo.evaluate((node: HTMLImageElement) => node.currentSrc)).toMatch(/\/screens\/graph.png$/);
  await expect.poll(() => photo.evaluate((node: HTMLImageElement) => node.naturalWidth)).toBe(1323);
});

test("a failed transformation falls back to an intact full-resolution capture", async ({page}) => {
  let requests = 0;
  await page.route("**/_next/image?*", route => { requests++; return route.abort(); });
  await page.goto("/");
  await page.getByRole("button",{ name:/Enlarge screenshot/ }).click();
  const photo = page.getByRole("dialog").locator("img");
  await expect.poll(() => photo.evaluate((node: HTMLImageElement) => node.naturalWidth)).toBe(1323);
  expect(requests).toBe(1);
});
