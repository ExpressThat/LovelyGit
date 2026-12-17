import { test, expect } from "@playwright/test";
import AxeBuilder from "@axe-core/playwright";
import fs from "node:fs";
import { origin } from "@/lib/product";

const slugs = fs.readdirSync("./src/content").filter(file => file.endsWith(".md")).map(file => file.slice(0,-3));
const routes = ["/", "/performance", "/download", ...slugs.map(s => s === "start" ? "/docs" : "/docs/" + s)];

test("sitemap, index and internal links agree with the published articles", async ({request}) => {
  const map = await (await request.get("/sitemap.xml")).text();
  const locs = [...map.matchAll(/<loc>([^<]+)<\/loc>/g)].map(m => m[1]);
  expect(locs.sort()).toEqual(routes.map(route => origin + route).sort());
  const index = await (await request.get("/search-index.json")).json();
  const hrefs = new Set<string>(index.map((entry: {href: string}) => entry.href));
  const screenshots = new Set<string>();
  const descriptions = new Set<string>();
  for (const route of routes) {
    const response = await request.get(route);
    expect(response.status(), route).toBe(200);
    const html = await response.text();
    const canonical = html.match(/rel="canonical" href="([^"]+)"/)?.[1];
    expect(new URL(canonical!).href).toBe(origin + route);
    const desc = html.match(/<meta name="description" content="([^"]+)"/)?.[1];
    expect(desc).toBeTruthy();
    descriptions.add(desc!);
    for (const match of html.matchAll(/<a [^>]*?href="(\/[^"]*)"/g)) {
      const [target, anchor] = match[1].split("#");
      expect(routes).toContain(target);
      if (anchor) expect(hrefs.has(match[1]) || match[1] === "/#performance", match[1]).toBeTruthy();
    }
    for (const link of hrefs) {
      const [target, anchor] = link.split("#");
      if (route === target && anchor) expect(html).toContain('id="' + anchor + '"');
    }
    for (const shot of html.matchAll(/<img [^>]*?src="(\/screens\/[^"]+)"/g)) screenshots.add(shot[1]);
    if (route.startsWith("/docs")) {
      expect(html).toContain("/screens/");
      expect(hrefs.has(route)).toBeTruthy();
    }
  }
  expect(descriptions.size).toEqual(routes.length);
  for (const file of screenshots) {
    const response = await request.get(file);
    expect(response.status(), file).toBe(200);
    expect(response.headers()["content-type"]).toContain("image/png");
    for (const format of ["webp", "avif"]) {
      const thumb = await request.get(file.replace("screens", "previews").replace(".png","." + format));
      expect(thumb.status(), file).toBe(200);
      expect(thumb.headers()["content-type"]).toContain("image/" + format);
    }
  }
  expect((await request.get("/docs/not-a-real-guide")).status()).toBe(404);
});

for (const path of routes) {
  test(`readable and accessible at ${path}`, async ({page}) => {
    const errors: string[] = [];
    page.on("pageerror", error => errors.push(error.message));
    await page.goto(path);
    await expect(page.locator("h1")).toHaveCount(1);
    await page.evaluate(() => document.fonts.ready);
    for (const width of [2560, 1440, 1141, 1024, 941, 851, 800, 768, 540, 390, 320]) {
      await page.setViewportSize({width,height:800});
      const fits = await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth);
      expect.soft(fits, `${width}px overflow on ${path}`).toBeTruthy();
      const controls = await page.locator(".mast > .brand, .mast button:visible, .mast a:visible").evaluateAll(
        items => items.every(item => {
          const box = item.getBoundingClientRect();
          return box.top >= 0 && box.left >= 0 && box.right <= innerWidth && box.bottom <= 76;
        })
      );
      expect.soft(controls, `${width}px clipped header controls at ${path}`).toBeTruthy();
      if (width === 1440 || width === 320) {
        const result = await new AxeBuilder({page}).analyze();
        expect.soft(result.violations.map(v => [v.id,v.nodes[0].target,v.nodes[0].failureSummary]), path).toEqual([]);
      }
    }
    expect(errors).toEqual([]);
  });
}
