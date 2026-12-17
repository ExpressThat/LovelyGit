import { expect, test } from "@playwright/test";
import { readFile } from "node:fs/promises";
import sharp from "sharp";
import { previewResponse } from "@/lib/social-response";

const card = { title: "Commit graph", category: "Documentation", shot: "graph", height: 630 };

function fixture() {
  const writes: Promise<void>[] = [];
  const paths: string[] = [];
  let missing = false;
  const env: CloudflareEnv = {
    ASSETS: {
      async fetch(url: string) {
        const path = new URL(url).pathname;
        paths.push(path);
        if (missing && path.endsWith("brand.png")) return new Response(null, { status: 404 });
        return new Response(await readFile("public" + path));
      },
    },
    IMAGES: {
      input() { throw Error("test resize failure"); },
    },
  };
  const worker = {env, ctx: { waitUntil(task: Promise<void>) { writes.push(task); } }};
  return { worker, paths, writes, setMissing(value: boolean) { missing = value; } };
}

test("a failed resize plus unavailable cache still produce the correct preview", async () => {
  const {worker, paths, writes} = fixture();
  const cache = {
    match: async () => { throw Error("test cache read failure"); },
    put: async () => { throw Error("test cache write failure"); },
  } as unknown as Cache;
  const failed = await previewResponse("history.png", card, worker, cache);
  expect(failed.status).toBe(200);
  expect(paths.filter(path => path === "/screens/graph.png")).toHaveLength(2);
  await Promise.all(writes);
  const local = await previewResponse("history.png", card);
  const image = Buffer.from(await failed.arrayBuffer());
  expect(await sharp(image).metadata()).toMatchObject({width:1200, height:630, format:"png"});
  expect(image.equals(Buffer.from(await local.arrayBuffer()))).toBe(true);
});

test("missing artwork returns an uncached 503 and a retry succeeds after recovery", async () => {
  const {worker, writes, setMissing} = fixture();
  const cached: Response[] = [];
  const cache = {
    match: async () => undefined,
    put: async (_key: Request, response: Response) => { cached.push(response); },
  } as unknown as Cache;
  setMissing(true);
  const failed = await previewResponse("history.png",card,worker,cache);
  expect(failed.status).toBe(503);
  expect(failed.headers.get("cache-control")).toBe("no-store");
  expect(failed.headers.get("retry-after")).toBe("60");
  expect(cached).toHaveLength(0);
  expect(writes).toHaveLength(0);

  setMissing(false);
  const retry = await previewResponse("history.png",card,worker,cache);
  expect(retry.status).toBe(200);
  await Promise.all(writes);
  expect(cached).toHaveLength(1);
  expect(await cached[0].arrayBuffer()).toEqual(await retry.arrayBuffer());
});
