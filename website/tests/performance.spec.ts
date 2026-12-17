import { expect, test } from "@playwright/test";
import AxeBuilder from "@axe-core/playwright";
import { buildSearch } from "@/lib/search";

// Recorded v0.1.0 pairs, in display order. Keep the ranges and approximate result.
const pairs = [
  ["Fetch","988.5 ms","1,201.3 ms"],
  ["Rebase","273.5 ms","294.7 ms"],
  ["Push","1.35–1.37 s","1.45–1.66 s"],
  ["Clone","4.53 s","≈ 5.0 s"],
  ["Initialise","251 ms","221.1 ms"],
  ["Pull","5,673.1 ms","1,436.3 ms"],
];

test("the six homepage measurements link from the preview to the benchmark report", async ({ page, request }) => {
  await page.goto("/");
  await expect(page.locator(".preview + #performance + #features")).toHaveCount(1);
  const results = page.locator("#performance");
  const timings = [
    ["Open a repository","289.63 ms","39,039"],
    ["Read the first 100 commits","51.12 ms","graph"],
    ["See the commit graph","249–290 ms","50,000"],
    ["Switch repositories","7.2–13.2 ms","loaded"],
    ["Inspect a commit","89 ms","three files"],
    ["Reopen a large diff","163.3 ms","100,000"],
  ];
  await expect(results.locator("dt")).toHaveText(timings.map(([name]) => name));
  await expect(results.locator(".metric-value")).toHaveText(timings.map(([,time]) => time));
  await expect(results).not.toContainText("Git CLI");
  for (const [task,,context] of timings) {
    await expect(results.locator("dl > div").filter({hasText:task})).toContainText(context);
  }
  await results.getByRole("link", { name:"Explore all benchmarks" }).click();
  await expect(page).toHaveURL(/\/performance$/);
  await expect(page.getByRole("link", {name:"Performance", exact:true})).toHaveAttribute("aria-current","page");
  for (const [name,time] of timings) {
    const row = page.locator("#desktop .bench-rows > div").filter({hasText:name});
    await expect(row.locator("strong")).toHaveText(time);
  }
  for (const [name,app,git] of pairs) {
    const row = page.locator("#results .bench-rows > div").filter({has:page.getByRole("heading",{name})});
    await expect(row.locator("dd")).toHaveText([app,git]);
  }
  await expect(page.getByRole("link", {name:"Read the benchmark guide"})).toHaveAttribute("href","/docs/performance");
  const lookup = buildSearch(await (await request.get("/search-index.json")).json());
  for (const query of ["perfomance","benchmarks","idle cpu","tab switching"]) {
    expect(lookup(query).slice(0,3).some(entry => entry.href.startsWith("/performance")),query).toBe(true);
  }
});

test("benchmark comparisons support keyboard navigation and work without JavaScript", async ({browser}) => {
  const page = await browser.newPage({ javaScriptEnabled:false, viewport:{width:320,height:720} });
  try {
    await page.goto("/performance");
    const first = page.getByRole("radio", {name:"Fetch"});
    await first.focus();
    for (const [name, app, git] of pairs) {
      const radio = page.getByRole("radio", {name});
      await expect(radio).toBeChecked();
      await expect(radio).toBeFocused();
      const visible = page.getByRole("figure");
      await expect(visible).toHaveCount(1);
      await expect(visible.locator("b")).toHaveText([app,git]);
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(320);
      await page.keyboard.press("ArrowRight");
    }
    await expect(first).toBeChecked();
  } finally {
    await page.close();
  }
});

test("alternate comparisons expose their values and sources with reduced motion", async ({page}) => {
  await page.emulateMedia({reducedMotion:"reduce"});
  await page.goto("/performance");
  for (const label of ["Push","Pull"]) {
    await page.locator("fieldset").getByText(label,{exact:true}).click();
    await expect(page.getByRole("radio", {name:label})).toBeChecked();
    const result = await new AxeBuilder({page}).analyze();
    expect(result.violations.map(v => [v.id,v.nodes[0].target])).toEqual([]);
  }
  const sources = await page.locator('main a[href*="/docs/performance/"]').evaluateAll(links =>
    links.map(a => a.getAttribute("href")));
  expect(sources.length).toBeGreaterThan(1);
  for (const href of sources) expect(href).toContain("/blob/v0.1.0/docs/performance/");
});
