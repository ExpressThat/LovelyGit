import { repo } from "./product";

// These are paired observations from the v0.1.0 reports, independent of releases/latest.
const revision = repo + "/blob/v0.1.0/";
export const ledger = revision + "docs/performance/verified-results.md";
const transfers = revision + "PERFORMANCE.md";

// See "Chromium-scale cold graph activation" and the desktop tests in the ledger.
// The two Chromium reader stages and the separate first-paint test have different clocks.
export const desktopTimings = [
  {
    name: "Open a repository", time: "289.63",
    summary: "Native open on a Chromium checkout with 39,039 loose tags.",
    detail: "LovelyGit’s native reader opened a local Chromium checkout with 39,039 loose tags and a 1.01 GB pack index. The timer stopped before reading the first page or drawing the graph.",
  },
  {
    name: "Read the first 100 commits", time: "51.12",
    summary: "First graph page in the same Chromium checkout, before rendering.",
    detail: "After the repository opened, the native reader prepared the first 100 graph rows. This was a separate phase of the same test. It excludes the time to display those rows.",
  },
  {
    name: "See the commit graph", time: "249–290",
    summary: "First rows on screen after a cold open with 50,000 packed commits.",
    detail: "This desktop test used two separate repositories with 50,000 packed commits each and an isolated cache. The clock stopped when the first rows appeared. It was a different test from the Chromium measurements above.",
  },
  {
    name: "Switch repositories", time: "7.2–13.2",
    summary: "From a tab click to updated content in an already loaded repository.",
    detail: "Six switches between two loaded repositories were timed from the click to the page updating the active tab and repository content. A first visit may need to read data from disk.",
  },
  {
    name: "Inspect a commit", time: "89",
    summary: "First display of the details for a commit that changed three files.",
    detail: "The desktop displayed the three-file commit details in 89 ms on first open and 19.3 ms on a warm open. The test timed the content becoming visible, including the work to display the changed files.",
  },
  {
    name: "Reopen a large diff", time: "163.3",
    summary: "Warm return to a 100,000-line diff in a 20,000-file repository.",
    detail: "The test reopened a modified file after the desktop had already displayed its diff once. First-time loading or editing the file can require more work.",
  },
];

export const measurements = [
  {
    task: "Fetch", workload: "64 MiB from a local remote",
    lovely: 988.5, git: 1201.3, unit: "ms", source: transfers,
    detail: "A new commit added a 64 MiB file that compressed poorly. The desktop timer stopped when that commit appeared. The Git timer stopped when the command finished.",
  },
  {
    task: "Rebase", workload: "100 commits · all kept in order",
    lovely: 273.5, git: 294.7, unit: "ms", source: ledger,
    detail: "An interactive rebase kept all 100 commits in order across 1,010 files. The plan left the history unchanged. Rewriting commits or resolving conflicts adds work.",
  },
  {
    task: "Push", workload: "64 MiB · warm local remote",
    lovely: 1.37, git: 1.66, low: { lovely: 1.35, git: 1.45 }, unit: "s", source: transfers,
    detail: "These are warm runs against a local remote with successive 64 MiB files. The two ranges show the shortest and longest recorded times. Internet uploads depend on your connection.",
  },
  {
    task: "Clone", workload: "5,000 files · local remote",
    lovely: 4.53, git: 5, unit: "s", approximate: true, source: ledger,
    detail: "The repository included two 64 MiB files. The desktop cloned and opened it. The direct clone timing was approximate. Both used a local remote to remove internet latency.",
  },
  {
    task: "Initialise", workload: "New repository · empty commit",
    lovely: 251, git: 221.1, unit: "ms", source: ledger,
    detail: "The desktop median includes showing the initial commit after the click. Direct Git ran init and created an empty commit. Each test started in a fresh directory.",
  },
  {
    task: "Pull", workload: "1,000 paths · local remote",
    lovely: 5673.1, git: 1436.3, unit: "ms", source: ledger,
    detail: "Pull updated 1,000 paths and added a 64 MiB file with eight checkout workers. The chart pairs one desktop run with the direct Git median from the checkout test. A second desktop run took 5,826.3 ms.",
  },
] as const;

export type Measurement = typeof measurements[number];
const format = new Intl.NumberFormat("en-GB", { maximumFractionDigits: 2 });

export function timing(item: Measurement, tool: "lovely" | "git") {
  if (tool === "git" && "approximate" in item) return "≈ " + item.git.toFixed(1) + " " + item.unit;
  const prefix = "low" in item ? format.format(item.low[tool]) + "–" : "";
  return prefix + format.format(item[tool]) + " " + item.unit;
}
