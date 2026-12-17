import { guides } from "@/lib/guides";
import { desktopTimings, measurements } from "@/lib/benchmarks";
import type { Entry } from "@/lib/search";
export const dynamic = "force-static";

const aliases: Record<string, string> = {
  "sync": "sync push pull fetch remote prune force lease upstream publish",
  "history": "history log oneline tree graph HEAD revision checkout detached hash inspect",
  "identity": "change author name email username GPG SSH sign signature signing config user.name",
  "search": "search commits ctrl f cmd find contributor hash",
  "branches": "checkout branch switch create rename delete tracking",
  "recovery": "missing offline unavailable lost repo disconnected moved reconnect locate repair",
  "shortcuts": "keyboard key bindings hotkeys command palette ctrl k cmd mac",
  "commits": "undo amend message draft edit last commit",
  "bisect": "bisect regression bug good bad",
  "appearance": "settings preferences custom colors colours theme dark mode fonts",
  "stashes": "stash pop restore shelve unshelve",
  "staging": "status partial staging stage unstage hunk line index working tree changes",
  "sparse": "sparse checkout cone patterns monorepo",
  "submodules": "submodule nested repository dependencies deinitialize",
  "lfs": "git lfs large file storage binary prune",
  "reset": "reset reflog soft mixed hard recover history",
  "performance": "speed memory benchmark latency allocation",
  "file-history": "blame annotate attribution",
  "start": "create initialize open clone repository repo",
  "rebase": "squash fixup reword drop rewrite interactive rebase",
  "diffs": "split view side by side diff differences whitespace wrap context",
  "ignore": "gitignore .gitignore git ignore exclude local discard",
};

function plain(text: string) {
  return text.replace(/!?\[([^\]]+)\]\([^)]+\)/g, "$1").replace(/[*`#]/g, "").replace(/\s+/g, " ").trim();
}

export function GET() {
  const pages: Entry[] = [
    { title: "Download LovelyGit", heading: "Windows, macOS and Linux", href: "/download",
      body: "Installers for x64 and ARM64, Apple silicon, Intel, AMD, AppImage, exe and pkg.",
      aliases: "installation install mac download x64 arm64 apple silicon linux windows macos" },
    { title: "Features", heading: "Explore LovelyGit", href: "/#features",
      body: "Free open source Git desktop client.", aliases: "home overview" },
    { title: "Performance", heading: "", href: "/performance",
      body: "Compare LovelyGit with command-line Git on Windows.",
      aliases: "speed benchmarks large repositories latency" },
    { title: "Performance", heading: "Desktop and Git benchmarks", href: "/performance#results",
      body: measurements.map(m => m.task + " " + m.workload).join(" "), aliases: "cli comparison timings" },
    { title: "Performance", heading: "Memory and idle CPU", href: "/performance#resources",
      body: "Resident RAM, startup time and large working trees.", aliases: "footprint files" },
    { title: "Performance", heading: "Desktop response times", href: "/performance#desktop",
      body: desktopTimings.map(t => t.name + " " + t.summary).join(" "), aliases: "tab switching graph loading" },
    ...guides.flatMap(g => [
      { title: g.title, heading: "", href: g.href, body: g.summary, aliases: aliases[g.slug] ?? "" },
      ...g.sections.map(section => ({
        title: g.title, heading: section.label, href: g.href + "#" + section.anchor,
        body: plain(section.body), aliases: "",
      })),
    ]),
  ];
  return Response.json(pages, { headers: { "X-Robots-Tag": "noindex" } });
}
