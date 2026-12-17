import { test, expect } from "@playwright/test";
import AxeBuilder from "@axe-core/playwright";

test("the manual is navigable without JavaScript and exposes links to crawlers", async ({browser, baseURL}) => {
  const page = await browser.newPage({javaScriptEnabled: false, baseURL});
  try {
    await page.goto("/docs");
    await page.getByRole("navigation", {name:"Documentation", exact:true})
      .getByRole("link", {name:"Stage and commit"}).click();
    await expect(page.getByRole("heading", {level:1})).toHaveText("Stage and commit");
    await page.getByRole("navigation", {name:"On this page"})
      .getByRole("link", {name:"Stage part of a file"}).click();
    await expect(page.getByRole("heading", {name:"Stage part of a file"})).toBeInViewport();
    await expect(page.locator("article figure").first()).toBeVisible();
  } finally {
    await page.close();
  }
});

test("keyboard shortcuts are optional and the setting survives a reload", async ({page}) => {
  await page.goto("/");
  const search = page.getByRole("button", {name:"Search LovelyGit"});
  await search.click();
  await page.getByRole("checkbox").uncheck();
  await page.keyboard.press("Escape");
  await page.reload();
  await expect(page.locator(".find kbd")).toHaveCount(0);
  await page.keyboard.press("/");
  await expect(page.getByRole("dialog")).toBeHidden();
  await page.keyboard.press("Meta+k");
  await expect(page.getByRole("textbox")).toBeFocused();
  await page.keyboard.type("fetch/pull");
  await expect(page.getByRole("textbox")).toHaveValue("fetch/pull");
  await page.keyboard.press("Escape");
});

test("phone navigation, keyboard focus and escaping a zoomed screenshot", async ({page}) => {
  await page.setViewportSize({width:320,height:640});
  await page.goto("/");
  await page.keyboard.press("Tab");
  await expect(page.getByRole("link", { name: "Skip to content" })).toBeFocused();
  await page.keyboard.press("Enter");
  await expect(page.locator("main")).toBeInViewport();
  const menu = page.getByRole("button", {name:"Navigation"});
  await menu.click();
  await expect(menu).toHaveAttribute("aria-expanded","true");
  await page.keyboard.press("Escape");
  await expect(menu).toBeFocused();
  await menu.click();
  await page.getByRole("navigation", {name:"Main"}).getByText("Documentation").click();
  await expect(page).toHaveURL(/\/docs$/);
  await page.getByText("Browse documentation").click();
  const open = await new AxeBuilder({page}).analyze();
  expect(open.violations.map(r => r.id)).toEqual([]);
  await page.getByRole("link",{name:"Appearance and settings",exact:true}).click();
  await expect(page.getByRole("heading", {level: 1})).toHaveText("Appearance and settings");
  const zoom = page.getByRole("button", {name:/Enlarge screenshot — Appearance shows/});
  await zoom.click();
  await page.getByRole("button",{name:"View at original size"}).click();
  const photo = page.getByRole("region",{name:"Full size screenshot"});
  await expect.poll(() => photo.locator("img").evaluate((img: HTMLImageElement) => img.naturalWidth)).toBe(1323);
  await photo.focus();
  await page.keyboard.press("ArrowRight");
  await expect.poll(() => photo.evaluate(node => node.scrollLeft)).toBeGreaterThan(0);
  await page.keyboard.press("Escape");
  await expect(zoom).toBeFocused();
});

test("forced colours, reduced motion, enlarged text and short viewports", async ({page}) => {
  await page.emulateMedia({forcedColors:"active", reducedMotion:"reduce"});
  await page.setViewportSize({width:360,height:440});
  for (const path of ["/","/download","/performance","/docs/branches","/docs/sparse"]) {
    await page.goto(path);
    await page.addStyleTag({ content: "p,li {font-size: 200% !important; line-height: 1.55;}" });
    expect.soft(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), path).toBeTruthy();
    await expect(page.locator("h1")).toBeVisible();
    await page.keyboard.press("Control+k");
    await expect(page.getByRole("textbox")).toBeFocused();
    await page.keyboard.press("Escape");
  }
});
