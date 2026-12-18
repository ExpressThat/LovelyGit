import { test, expect } from "@playwright/test";
import { readFile } from "node:fs/promises";
import { origin } from "@/lib/product";

const policy = "ai-train=yes, search=yes, ai-input=yes";

test("the Worker publishes every sitemap page once in both agent indexes", async ({request}) => {
  const sitemap = await (await request.get("/sitemap.xml")).text();
  const urls = [...sitemap.matchAll(/<loc>([^<]+)<\/loc>/g)].map(m => new URL(m[1]));
  const indexes = await Promise.all(["/llms.txt","/llms-full.txt"].map(async path => {
    const res = await request.get(path, {maxRedirects:0});
    expect(res.status(),path).toBe(200);
    expect(res.headers()["content-type"]).toContain("text/plain");
    expect(res.headers()["content-signal"]).toBe(policy);
    return res.text();
  }));
  const [short, full] = indexes;
  const headers = await readFile(".open-next/assets/_headers", "utf8");
  expect(short.match(/^- \[/gm)).toHaveLength(urls.length);
  expect(full.match(/^Preferred fetch: /gm)).toHaveLength(urls.length);
  for (const url of urls) {
    const path = url.pathname;
    const mirror = (path === "/" ? "/index" : path) + ".md";
    expect(short.split("](" + origin + mirror + ")")).toHaveLength(2);
    expect(full).toContain("Preferred fetch: " + origin + mirror);
    const res = await request.get(mirror, {maxRedirects:0});
    expect(res.status(),mirror).toBe(200);
    expect(res.headers()["content-type"],mirror).toContain("text/markdown");
    expect(res.headers()["content-signal"],mirror).toBe(policy);
    const link = res.headers().link;
    expect(link, mirror).toMatch(/^<[^>]+>; rel="canonical"$/);
    // Wrangler rewrites the configured upstream origin in Link to its local URL.
    // Verify the exact production target in the bundle as well as the served path.
    const expected = path === "/" ? origin : url.href;
    expect(headers).toContain(mirror + '\n  Link: <' + expected + '>; rel="canonical"');
    const target = new URL(link.split(">")[0].slice(1));
    expect([url.href,new URL(path,res.url()).href]).toContain(target.href);
    const md = (await res.text()).trim().replaceAll("\r","");
    expect(md).toMatch(/^# /);
    expect(md).not.toContain("<script");
    if (path.startsWith("/docs")) {
      const slug = path === "/docs" ? "start" : path.split("/").at(-1);
      const source = await readFile("src/content/" + slug + ".md","utf8");
      const restored = md.replaceAll("](" + origin + "/", "](/").replace("\n\n> ", "\n\n");
      expect(restored).toBe(source.trim().replaceAll("\r",""));
      // The full document has a directory summary and an inline copy of the
      // guide. Within that copy, the summary must only appear in the preamble.
      const body = md.slice(md.indexOf("## "));
      expect(full.replaceAll("\r","")).toContain("Preferred fetch: " + origin + mirror + "\n\n" + body);
    }
  }
  expect((await request.get("/docs/unknown.md")).status()).toBe(404);
});

test("prerendered HTML exposes discovery links and retains a single schema graph", async ({request}) => {
  const map = await (await request.get("/sitemap.xml")).text();
  for (const [,url] of map.matchAll(/<loc>([^<]+)<\/loc>/g)) {
    const path = new URL(url).pathname;
    const response = await request.get(path);
    expect(response.headers()["content-signal"],path).toBe(policy);
    const html = await response.text();
    expect(html.match(/type="application\/ld\+json"/g)).toHaveLength(1);
    const head = html.split("</head>")[0];
    for (const target of ["/llms.txt",(path === "/" ? "/index" : path) + ".md"]) {
      const links = head.match(/<link [^>]*rel="alternate"[^>]*>/g) ?? [];
      expect(links.filter(tag => tag.includes('href="' + target + '"')),path + " " + target).toHaveLength(1);
    }
  }
});
