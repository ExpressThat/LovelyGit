import { origin } from "@/lib/product";
import { guides } from "@/lib/guides";
export default function sitemap() {
  return ["/", "/download", "/performance", ...guides.map(g => g.href)].map(path => ({ url: origin + path }));
}
