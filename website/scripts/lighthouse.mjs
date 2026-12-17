// Run against a local production server. No categories or audits are disabled.
import lighthouse from "lighthouse";
import desktop from "lighthouse/core/config/desktop-config.js";
import { launch } from "chrome-launcher";

const base = new URL(process.env.SITE_URL ?? "http://127.0.0.1:8787");
if (!["localhost", "127.0.0.1"].includes(base.hostname)) throw Error("Use a local server");
const requested = process.argv.slice(2);
const routes = requested.length ? requested : await getPages();
async function getPages() {
  const map = await fetch(new URL("/sitemap.xml", base));
  if (!map.ok) throw Error("Cannot load sitemap");
  const urls = [...(await map.text()).matchAll(/<loc>([^<]+)<\/loc>/g)];
  if (!urls.length) throw Error("Sitemap is empty");
  return urls.map(match => new URL(match[1]).pathname);
}
const chrome = await launch({chromeFlags:["--headless=new","--no-first-run","--no-default-browser-check"]});
try {
  for (const path of routes) {
    for (const mode of ["mobile", "desktop"]) {
      const url = new URL(path, base);
      if (url.origin !== base.origin) throw Error("Unexpected test URL");
      const options = { port: chrome.port, logLevel: "error", output: "json" };
      const { lhr } = await lighthouse(url.href, options, mode === "desktop" ? desktop : undefined);
      if (lhr.runtimeError) throw Error(lhr.runtimeError.message);
      const scores = Object.fromEntries(Object.entries(lhr.categories).map(([k,v]) => [k, Math.round(v.score * 100)]));
      const misses = Object.values(lhr.categories).flatMap(c => c.auditRefs)
        .filter(a => a.weight > 0 && lhr.audits[a.id].score !== null && lhr.audits[a.id].score < 1)
        .map(a => [a.id, lhr.audits[a.id].displayValue ?? lhr.audits[a.id].title]);
      console.log(JSON.stringify({path, mode, scores, misses}));
      if (Object.values(scores).some(score => score < 100)) process.exitCode = 1;
    }
  }
} finally {
  await chrome.kill();
}
