import { processNextBuildOutput } from "@agentmarkup/next";
import { mkdir, readFile, writeFile } from "node:fs/promises";
import { origin, signals } from "../src/lib/site.mjs";

// Run after prerendering, before OpenNext copies the HTML. Treat .next as
// the project root so generated files never overwrite hand-authored assets.
const app = ".next/server/app";
const output = ".next/public";
const sitemap = await readFile(app + "/sitemap.xml.body", "utf8");
const urls = [...sitemap.matchAll(/<loc>([^<]+)<\/loc>/g)].map(match => new URL(match[1]));
const groups = new Map();
await mkdir(output + "/docs", {recursive:true});

for (const url of urls) {
  const path = url.pathname;
  if (url.origin !== origin || !/^\/(?:[a-z-]+(?:\/[a-z-]+)*)?$/.test(path)) {
    throw Error("Unexpected sitemap entry " + url);
  }
  const route = path === "/" ? "/index" : path;
  const html = await readFile(app + route + ".html", "utf8");
  const json = html.match(/<script type="application\/ld\+json">([^<]+)<\/script>/)?.[1];
  const page = JSON.parse(json)["@graph"].find(node => node.url === url.href && node.description);
  if (!page) throw Error("Missing page metadata for " + path);
  const group = page.articleSection ?? "LovelyGit";
  if (!groups.has(group)) groups.set(group, []);
  groups.get(group).push({title:page.headline ?? page.name, url:path, description:page.description});

  // Agentmarkup preserves existing mirrors. Use the original guide without
  // the navigation, repeated table of contents or screenshot controls.
  if (page["@type"] === "TechArticle") {
    const slug = path === "/docs" ? "start" : path.split("/").at(-1);
    const source = await readFile("src/content/" + slug + ".md", "utf8");
    // A quoted summary is Agentmarkup's preamble format. This keeps the
    // summary from appearing twice in the combined document.
    const markdown = source.replaceAll("\r", "")
      .replace(/^(# [^\n]+\n\n)/, "$1> ")
      .replace(/\]\(\/(?!\/)/g, "](" + origin + "/");
    await writeFile(output + route + ".md", markdown);
  }
}

const result = await processNextBuildOutput({
  site: origin,
  name: "LovelyGit",
  description: "An open-source desktop Git client for Windows, macOS and Linux, published by ExpressThat.",
  llmsTxt: {
    sections: Array.from(groups, ([title,entries]) => ({title,entries})),
    replaceExisting: true,
  },
  llmsFullTxt: {enabled:true, replaceExisting:true},
  markdownPages: {enabled:true},
  contentSignalHeaders: signals,
}, {projectDir: ".next", distDir: "."});

for (const key of ["llmsTxtEntries", "llmsFullTxtEntries", "markdownCanonicalHeadersCount"]) {
  if (!urls.length || result[key] !== urls.length) {
    throw Error("Agentmarkup coverage mismatch for " + key + " (" + result[key] + "/" + urls.length + ")");
  }
}

