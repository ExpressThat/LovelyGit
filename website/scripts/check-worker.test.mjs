import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import { test } from "node:test";
import { fileURLToPath } from "node:url";

const script = fileURLToPath(new URL("./check-worker.mjs", import.meta.url));

function fixture(t) {
  const cwd = mkdtempSync(join(tmpdir(), "lovelygit-assets-"));
  t.after(() => rmSync(cwd, {recursive:true, force:true}));
  function write(file, content) {
    const path = join(cwd, file);
    mkdirSync(dirname(path), {recursive:true});
    writeFileSync(path, content);
  }
  for (const file of [
    ".open-next/.build/open-next.config.edge.mjs",
    ".open-next/worker.js",
    ".open-next/assets/favicon.ico",
    ".open-next/assets/previews/graph-small.avif",
    ".open-next/assets/share-fonts/600.woff",
    ".open-next/assets/docs/other.txt",
    ".next/public/docs/history.md",
    ".next/public/llms.txt",
    ".next/public/llms-full.txt",
    ".next/public/_headers",
  ]) write(file, file);
  return {
    run: () => spawnSync(process.execPath, [script], {cwd, encoding:"utf8"}),
    read: name => readFileSync(join(cwd, ".open-next/assets", name), "utf8"),
    write,
  };
}

test("merge generated assets into an existing Worker bundle and allow repeat checks", t => {
  const {run, read} = fixture(t);
  for (let i = 0; i < 2; i++) {
    const result = run();
    assert.equal(result.status, 0, result.stderr);
    assert.equal(read("docs/history.md"), ".next/public/docs/history.md");
    assert.equal(read("docs/other.txt"), ".open-next/assets/docs/other.txt");
    assert.equal(read("favicon.ico"), ".open-next/assets/favicon.ico");
    assert.equal(read("_headers"), ".next/public/_headers");
  }
});

test("a conflicting file fails the build without overwriting it", t => {
  const {run, read, write} = fixture(t);
  write(".open-next/assets/docs/history.md", "existing content");
  const result = run();
  assert.notEqual(result.status, 0);
  assert.match(result.stderr, /history\.md/);
  assert.equal(read("docs/history.md"), "existing content");
});

test("a missing compiled config still blocks deployment", t => {
  const {run, write} = fixture(t);
  write(".open-next/.build/open-next.config.edge.mjs", "");
  const result = run();
  assert.notEqual(result.status, 0);
  assert.match(result.stderr, /Missing Worker output.*open-next.config.edge.mjs/);
});
