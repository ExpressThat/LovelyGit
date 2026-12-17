import { expect, test } from "@playwright/test";
import { createHash } from "node:crypto";
import sharp from "sharp";
import { origin } from "@/lib/product";

const bots = ["facebookexternalhit/1.1", "Twitterbot/1.0", "LinkedInBot/1.0"];

test("each alternate host redirects every published page directly to www", async ({request}) => {
  const canonical = "https://www.lovelygit.com";
  const aliases = ["lovelygit.com", "lovelygit.net", "www.lovelygit.net", "lovelygit.org", "www.lovelygit.org"];
  const map = await request.get("/sitemap.xml", {maxRedirects:0});
  expect(map.status()).toBe(200);
  const sitemap = await map.text();
  const urls = [...sitemap.matchAll(/<loc>([^<]+)<\/loc>/g)].map(m => new URL(m[1]));
  expect(urls.length).toBeGreaterThan(30);
  for (const url of urls) {
    const path = url.pathname + "?utm_source=github&ref=release";
    const get = (host: string) => request.get("http://127.0.0.1:8788" + path, {
      headers: { Host: host }, maxRedirects: 0,
    });
    for (const alias of aliases) {
      const response = await get(alias);
      expect(response.status(), alias + path).toBe(308);
      expect(new URL(response.headers().location).href).toBe(canonical + path);
    }
    expect(url.origin).toBe(canonical);
    const page = await get("www.lovelygit.com");
    expect(page.status()).toBe(200);
    const href = (await page.text()).match(/rel="canonical" href="([^"]+)"/)?.[1];
    expect(new URL(href!).href).toBe(url.href);
  }
});

test("every sitemap page has crawler-visible metadata, icons and linked structured data", async ({request, page}) => {
  const robots = await (await request.get("/robots.txt")).text();
  expect(robots).toContain("Allow: /");
  expect(robots).toContain("Sitemap: " + origin + "/sitemap.xml");
  expect((await request.get("/search-index.json")).headers()["x-robots-tag"]).toBe("noindex");
  const map = await (await request.get("/sitemap.xml")).text();
  const urls = [...map.matchAll(/<loc>([^<]+)<\/loc>/g)].map(m => m[1]);
  const titles = new Set<string>();
  expect(urls.length).toBeGreaterThan(30);
  for (const url of urls) {
    const path = new URL(url).pathname;
    const slug = path === "/" ? "home" : path === "/docs" ? "start" : path.split("/").at(-1);
    const docs = path.startsWith("/docs");
    const image = origin + "/social/" + (path === "/performance" ? "benchmarks" : slug);
    for (const bot of bots) {
      const response = await request.get(path, {headers: {"User-Agent": bot}});
      expect(response.status(), url).toBe(200);
      const html = await response.text();
      const {title, meta, links, graph} = await page.evaluate(raw => {
        const doc = new DOMParser().parseFromString(raw, "text/html");
        const tags = [...doc.head.querySelectorAll("meta")];
        const meta = Object.fromEntries(tags.map(tag => [tag.name || tag.getAttribute("property"), tag.content]));
        const links = [...doc.head.querySelectorAll("link")].map(a => [a.rel,a.getAttribute("href")]);
        const data = doc.querySelector('script[type="application/ld+json"]')?.textContent;
        return {title:doc.title, meta, links, graph: JSON.parse(data || "{}")["@graph"]};
      }, html);
      expect(title, path).toContain("LovelyGit");
      titles.add(title);
      expect(new URL(links.find(([rel]) => rel === "canonical")![1]!).href).toBe(url);
      expect(links).toEqual(expect.arrayContaining([
        ["manifest","/manifest.webmanifest"], ["icon","/favicon.ico"], ["icon","/favicon.svg"],
        ["apple-touch-icon","/apple-touch-icon.png"], ["mask-icon","/icons/pinned.svg"],
      ]));
      expect(meta["msapplication-config"]).toBe("/browserconfig.xml");
      expect(meta.robots).toBe("index, follow");
      expect(meta.googlebot).toContain("max-image-preview:large");
      expect(meta.description.length).toBeGreaterThan(35);
      expect(meta["og:image:alt"].length).toBeGreaterThan(15);
      expect(new URL(meta["og:url"]).href).toBe(url);
      expect(meta, bot + " " + path).toMatchObject({
        "og:title":title, "og:site_name":"LovelyGit", "og:locale":"en_GB",
        "og:description":meta.description, "og:type":docs ? "article" : "website",
        "og:image":image + ".png", "og:image:secure_url":image + ".png",
        "og:image:type":"image/png", "og:image:width":"1200", "og:image:height":"630",
        "twitter:card":"summary_large_image", "twitter:title":title,
        "twitter:description":meta.description, "twitter:image":image + "-x.png",
        "twitter:image:alt":meta["og:image:alt"],
      });
      const type = docs ? "TechArticle" : path === "/" ? "SoftwareApplication" : "WebPage";
      expect(graph).toContainEqual(expect.objectContaining({"@type":type, image:image+".png", url}));
      if (path !== "/") {
        const trail = graph.find((node: Record<string,string>) => node["@type"] === "BreadcrumbList");
        expect(trail.itemListElement.at(-1).item).toBe(url);
      }
    }
  }
  expect(titles.size).toBe(urls.length);
});

test("the Worker renders two distinct, correctly sized PNGs per page and caches them", async ({request}) => {
  test.setTimeout(180_000);
  const map = await (await request.get("/sitemap.xml")).text();
  const fingerprints = new Set<string>();
  const urls = [...map.matchAll(/<loc>([^<]+)<\/loc>/g)].map(m => m[1]);
  for (const url of urls) {
    const path = new URL(url).pathname;
    const page = await (await request.get(path)).text();
    for (const [tag, height] of [["og:image",630],["twitter:image",600]] as const) {
      const link = page.match(new RegExp(`(?:name|property)="${tag}" content="([^"]+)"`))![1];
      const src = new URL(link).pathname;
      const response = await request.get(src);
      expect(response.status(), src).toBe(200);
      expect(response.headers()["content-type"]).toBe("image/png");
      expect(response.headers()["cache-control"]).toContain("s-maxage=86400");
      const bytes = await response.body();
      expect(await sharp(bytes).metadata(), src).toMatchObject({width:1200, height, format:"png"});
      expect(bytes.length).toBeLessThan(5_000_000);
      fingerprints.add(createHash("sha256").update(bytes).digest("hex"));
    }
  }
  expect(fingerprints.size).toBe(urls.length*2);
  const original = await request.get("/social/home.png");
  const query = await request.get("/social/home.png?title=edited&url=https://example.invalid/");
  expect(query.headers()["x-preview-cache"]).toBe("HIT");
  expect((await query.body()).equals(await original.body())).toBe(true);
  expect((await request.head("/social/home.png")).headers()["content-type"]).toBe("image/png");
});

test("invalid preview names never render arbitrary content or get cached", async ({request}) => {
  for (const name of ["unknown.png","home.jpg","home-x-x.png","constructor.png","home%2Fother.png"]) {
    const response = await request.get("/social/" + name);
    expect(response.status(), name).toBe(404);
    expect(response.headers()["cache-control"]).toContain("no-store");
  }
  expect((await request.post("/social/home.png")).status()).toBe(405);
});
