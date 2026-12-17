import { getCloudflareContext } from "@opennextjs/cloudflare";
import { previewResponse } from "@/lib/social-response";
import { guides } from "@/lib/guides";

function cardDetails(file: string) {
  const match = /^([a-z][a-z-]*?)(-x)?\.png$/.exec(file);
  if (!match) return;
  const [, slug, wide] = match;
  const height = wide ? 600 : 630;
  if (slug === "home") {
    return { height, title: "A Git client you’ll love.", category: "Open source · Desktop", shot: "graph" };
  }
  if (slug === "download") {
    return { height, title: "Download LovelyGit", category: "Windows · macOS · Linux", shot: "stage" };
  }
  if (slug === "benchmarks") {
    return { height, title: "How fast is LovelyGit?", category: "Performance benchmarks", shot: "graph" };
  }
  const guide = guides.find(item => item.slug === slug);
  if (guide) return { height, title: guide.title, category: "Documentation", shot: guide.preview.name };
}

export const dynamic = "force-dynamic";

type Context = { params: Promise<{file: string}> };
export async function GET(_request: Request, {params}: Context) {
  const {file} = await params;
  const card = cardDetails(file);
  if (!card) return new Response(null, {status: 404, headers: {"Cache-Control":"no-store"}});

  // Only the deployed Worker and Wrangler have the Cloudflare Cache API.
  const cache = (globalThis.caches as CacheStorage & {default?: Cache})?.default;
  const worker = cache ? getCloudflareContext() : undefined;
  return previewResponse(file, card, worker, cache);
}
