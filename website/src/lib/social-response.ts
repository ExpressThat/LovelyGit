import { readFile } from "node:fs/promises";
import { origin } from "./product";
import { renderCard, type Card } from "./social";

interface WorkerContext {
  env: CloudflareEnv & {WORKER_VERSION?: {id: string}};
  ctx: {waitUntil(promise: Promise<void>): void};
}

async function asset(path: string, env?: CloudflareEnv) {
  if (!env) return new Response(await readFile("public/" + path));
  if (!env.ASSETS) throw Error("Missing ASSETS binding");
  const response = await env.ASSETS.fetch(origin + "/" + path);
  if (!response.ok || !response.body) throw Error("Unable to read " + path);
  return response;
}

async function screenshot(name: string, env?: CloudflareEnv) {
  const path = "screens/" + name + ".png";
  const source = await asset(path, env);
  if (env?.IMAGES) {
    try {
      const result = await env.IMAGES.input(source.body!)
        .transform({width: 570}).output({format: "image/png"});
      return await new Response(result.image()).arrayBuffer();
    } catch (error) {
      console.warn("Social image resize failed", name, error);
      return (await asset(path, env)).arrayBuffer();
    }
  }
  return source.arrayBuffer();
}

async function resources(shot: string, env?: CloudflareEnv) {
  const bytes = async (path: string) => (await asset(path, env)).arrayBuffer();
  const fonts = ([400, 600] as const).map(async weight => ({
    name: "Geist", weight, data: await bytes(`share-fonts/${weight}.woff`),
  }));
  return Promise.all([Promise.all(fonts), bytes("icons/brand.png"), screenshot(shot, env)] as const);
}

export async function previewResponse(file: string, card: Card, worker?: WorkerContext, cache?: Cache) {
  try {
    const env = worker?.env;
    const version = env?.WORKER_VERSION?.id ?? "local";
    const key = new Request(`${origin}/social/${file}?version=${version}`);
    const hit = await cache?.match(key).catch(error => {
      console.warn("Social cache lookup failed", error);
    });
    if (hit) {
      const response = new Response(hit.body, hit);
      response.headers.set("X-Preview-Cache", "HIT");
      return response;
    }
    const [fonts, brand, image] = await resources(card.shot, env);
    const bytes = await renderCard(card, fonts, brand, image);
    const response = new Response(bytes, {headers: {
      "Content-Type": "image/png",
      "Cache-Control": "public, max-age=3600, s-maxage=86400",
      "X-Content-Type-Options": "nosniff",
      "X-Preview-Cache": cache ? "MISS" : "LOCAL",
    }});
    if (cache && worker) {
      worker.ctx.waitUntil(cache.put(key, response.clone()).catch(error => {
        console.warn("Social cache write failed", error);
      }));
    }
    return response;
  } catch (error) {
    console.error("Could not render social preview", file, error);
    return new Response(null, {status: 503, headers: {"Cache-Control":"no-store", "Retry-After":"60"}});
  }
}
