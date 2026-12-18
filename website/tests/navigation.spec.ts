import { test, expect, type Page } from "@playwright/test";
import AxeBuilder from "@axe-core/playwright";
import { buildSearch } from "@/lib/search";

async function audit(page: Page) {
  const results = await new AxeBuilder({ page }).analyze();
  expect(results.violations.map(v => [v.id, v.nodes[0].failureSummary, v.nodes[0].target])).toEqual([]);
}

test("fuzzy matching across ordinary Git terms, transpositions, aliases and headings", async ({request}) => {
  const lookup = buildSearch(await (await request.get("/search-index.json")).json());
  for (const [query, path] of Object.entries({
    "git psuh": "sync", "git status": "staging", "change username": "identity",
    "git log --oneline": "history", "ctrl f": "search", "switch brnch": "branches",
    "chery pik": "pick-revert", "git lsf": "lfs", "comit histroy": "history",
    "ammend": "commits", "undo last commit": "commits", "shrtcuts": "shortcuts",
    "stage line": "staging", "StAsh pops": "stashes", "reflg": "reset",
    "submoduels": "submodules", "conflic reslution": "conflicts", "git ingore": "ignore",
    "lost repo": "recovery", "apple silicon": "download", "braNchés": "branches",
    "signing commit": "identity", "monorepo": "sparse", "reb": "rebase",
    "COMMIT SIGNING": "identity", "how do I clone": "clone-an-existing-project",
  })) {
    expect.soft(lookup(query).slice(0,3).map(r => r.href).join(" "), query).toContain(path);
  }
  expect(lookup("noresultforzzq")).toEqual([]);
  expect(lookup("?!")).toEqual([]);
  expect(lookup("  ").length).toBeGreaterThan(0);
});

test("keyboard search, dismissal, shortcuts and navigation", async ({ page }) => {
  await page.goto("/");
  const launch = page.getByRole("button", { name: "Search LovelyGit" });
  await launch.focus();
  await page.keyboard.press("Enter");
  const field = page.getByRole("textbox");
  await expect(field).toBeFocused();
  await field.fill("chery pik");
  const first = page.getByRole("dialog").getByRole("link").first();
  await expect(first).toHaveAttribute("href", /pick-revert/);
  await page.keyboard.press("ArrowDown");
  await expect(first).toBeFocused();
  await page.keyboard.press("ArrowUp");
  await expect(field).toBeFocused();
  await audit(page);
  await page.keyboard.press("Escape");
  await expect(launch).toBeFocused();
  await page.keyboard.press("/");
  await field.fill("zzzzqqq");
  await expect(page.getByRole("status")).toContainText("No matches");
  await page.getByRole("checkbox").uncheck();
  await page.keyboard.press("Escape");
  await page.keyboard.press("/");
  await expect(field).toBeHidden();
  await page.keyboard.press("Control+k");
  await field.fill("how do i clone");
  await page.keyboard.press("Enter");
  await expect(page).toHaveURL(/docs#clone-an-existing-project/);
  await expect(page.locator("#clone-an-existing-project")).toBeInViewport();
});

test("a delayed close event cannot erase a new search after reopening", async ({page}) => {
  await page.goto("/");
  const launch = page.getByRole("button", {name:"Search LovelyGit"});
  await launch.click();
  const field = page.getByRole("textbox");
  await field.fill("history");
  await page.keyboard.press("Escape");
  await launch.click();
  await expect(field).toHaveValue("");
  await field.fill("how do i clone");
  await page.getByRole("dialog").dispatchEvent("close");
  await expect(field).toHaveValue("how do i clone");
  await expect(page.getByRole("dialog").getByRole("link").first()).toHaveAttribute("href","/docs#clone-an-existing-project");
});

test("search recovers after an index request fails", async ({page}) => {
  await page.route("**/search-index.json", route => route.abort(), {times:1});
  await page.goto("/");
  await page.getByRole("button", { name: "Search LovelyGit" }).click();
  await page.getByRole("button", {name:"Retry search"}).click();
  await expect(page.getByRole("dialog").getByRole("link").first()).toBeVisible();
});

test("gallery uses unmodified screenshots and supports keyboard zoom", async ({page}) => {
  await page.goto("/");
  for (const [label, file] of Object.entries({
    "Split diff":"stage", "Themes":"appearance", "Command palette":"palette", "Commit graph":"graph",
  })) {
    const toggle = page.getByRole("button", {name:label, exact:true});
    await toggle.click();
    await expect(toggle).toHaveAttribute("aria-pressed","true");
    await expect(page.locator(".frame img")).toHaveAttribute("src", "/screens/"+file+".png");
  }
  const zoom = page.getByRole("button", {name:/Enlarge screenshot/});
  await zoom.click();
  await expect(page.getByRole("dialog")).toBeVisible();
  await audit(page);
  await page.keyboard.press("Escape");
  await expect(zoom).toBeFocused();
});

const latest = "https://github.com/ExpressThat/LovelyGit/releases/latest";

test("the footer credit links to Ross Searle’s portfolio across the site", async ({page}) => {
  for (const path of ["/", "/performance", "/download", "/docs/history"]) {
    await page.goto(path);
    const footer = page.getByRole("contentinfo");
    const credit = footer.getByRole("link", { name: /Ross Searle/ });
    await expect(credit).toHaveAttribute("href", "https://www.rosssearle.com/");
    await expect(footer).toContainText("© ExpressThat");
    await expect(footer.locator(".publisher")).toHaveText("An ExpressThat product");
    await expect(footer.locator(".publisher strong")).toBeVisible();
    await credit.focus();
    await expect(credit).toBeFocused();
    await expect(credit).toBeInViewport();
  }
  for (const width of [320, 768, 1280]) {
    await page.setViewportSize({width, height: 740});
    const result = await new AxeBuilder({page}).include("footer").analyze();
    expect(result.violations.map(v => v.id)).toEqual([]);
    expect(await page.locator("footer a").evaluateAll(links =>
      links.every(link => link.getBoundingClientRect().right <= innerWidth))).toBe(true);
  }
});

test("release notes and software metadata follow GitHub's latest release without JavaScript", async ({ browser }) => {
  const page = await browser.newPage({ javaScriptEnabled: false });
  try {
    for (const route of ["/", "/download"]) {
      await page.goto(route);
      const notes = page.getByRole("main").getByRole("link", {name: /release notes/i});
      await expect(notes).toHaveAttribute("href", latest);
      await expect(notes).not.toHaveText(/v\d+\.\d+/);
      await expect(page.getByRole("navigation", {name:"Main"}).getByRole("link", {name:/Releases/}))
        .toHaveAttribute("href", latest);
      const data = JSON.parse(await page.locator('script[type="application/ld+json"]').innerText());
      const app = data["@graph"].find((item: Record<string, string>) => item["@type"] === "SoftwareApplication")
        ?? data["@graph"].find((item: Record<string, string>) => item["@type"] === "WebPage").mainEntity;
      expect(app.releaseNotes).toBe(latest);
      expect(app).not.toHaveProperty("softwareVersion");
    }
  } finally {
    await page.close();
  }
});

test("the early release warning precedes every installer without JavaScript", async ({ browser }) => {
  const page = await browser.newPage({ javaScriptEnabled: false, viewport: {width: 320, height: 720} });
  try {
    await page.goto("/download");
    const notice = page.getByRole("note", { name: "Early release" });
    await expect(notice).toBeVisible();
    await expect(notice).toContainText("active development");
    await expect(notice).toContainText("Back up important work");
    await expect(notice).toContainText("destructive actions");
    await expect(notice.getByRole("link", { name: "Share feedback on GitHub" }))
      .toHaveAttribute("href", "https://github.com/ExpressThat/LovelyGit/issues");
    await expect(page.locator('[role="note"] ~ .systems a')).toHaveCount(6);
  } finally {
    await page.close();
  }
});

test("all six download buttons point to the matching latest release asset", async ({ page }) => {
  await page.goto("/download");
  const packages = [
    ["Windows", "win", "-Setup.exe"],
    ["macOS", "osx", "-Setup.pkg"],
    ["Linux", "linux", ".AppImage"],
  ];
  await expect(page.locator(".systems a")).toHaveCount(6);
  for (const [name, id, suffix] of packages) {
    for (const arch of ["arm64", "x64"]) {
      const button = page.getByRole("link", {name: new RegExp(`Download for ${name} .*${arch}`, "i")});
      await expect(button).toBeVisible();
      await expect(button).toHaveAttribute("href", `${latest}/download/expressthat.lovelygit-${id}-${arch}${suffix}`);
    }
  }
});
