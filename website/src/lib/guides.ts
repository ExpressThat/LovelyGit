import { articles } from "./articles";

const groups = {
  "Getting started": ["start", "workspace", "shortcuts", "appearance"],
  "Explore history": ["history", "search", "file-history", "compare", "bisect"],
  "Working changes": ["staging", "diffs", "commits", "identity", "ignore", "stashes", "patches"],
  "Branches & remotes": ["branches", "sync", "remotes", "tags", "worktrees"],
  "Integrate & recover": ["merge", "conflicts", "rebase", "pick-revert", "reset", "recovery"],
  "Large repositories": ["sparse", "submodules", "lfs", "performance"],
};

export function fragment(text: string) {
  return text.toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, "");
}

export const guides = Object.entries(groups).flatMap(([group, slugs]) =>
  slugs.map(slug => {
    const [intro, ...parts] = articles[slug].replaceAll("\r", "").trim().split(/^## /m);
    const [title, summary] = intro.slice(2).trim().split("\n\n");
    const sections = parts.map(part => {
      const [label, ...body] = part.split("\n");
      return { label, anchor: fragment(label), body: body.join("\n").trim() };
    });
    if (!summary || !sections.length || new Set(sections.map(s => s.anchor)).size !== sections.length) {
      throw new Error("Invalid headings in " + slug);
    }
    const images = sections.flatMap(s => [...s.body.matchAll(/!\[(.*?)\]\(\/screens\/([\w-]+)\.png\)/g)]);
    const shot = images.find(match => match[2] === slug) ?? images[0];
    if (!shot) throw new Error("Missing social preview screenshot for " + slug);
    const preview = { name: shot[2], alt: shot[1] };
    return { slug, group, title, summary, sections, preview, href: slug === "start" ? "/docs" : "/docs/" + slug };
  })
);
export type Guide = typeof guides[number];
