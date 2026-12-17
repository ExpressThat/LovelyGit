import { latestRelease, origin, repo } from "@/lib/product";
import { home, socialImage } from "@/lib/seo";

const publisher = {
  "@type": "Organization",
  "@id": origin + "/#publisher",
  name: "ExpressThat",
  logo: origin + "/icons/icon-512.png",
};
export const website = {
  "@type": "WebSite", "@id": origin + "/#website",
  name: "LovelyGit", url: origin + "/", inLanguage: "en", publisher,
};
export const software = {
  "@type": "SoftwareApplication",
  "@id": origin + "/#software",
  name: "LovelyGit",
  description: home.description,
  applicationCategory: "DeveloperApplication",
  operatingSystem: ["Windows", "macOS", "Linux"],
  releaseNotes: latestRelease,
  url: origin + "/",
  image: socialImage("home"),
  screenshot: origin + "/screens/graph.png",
  downloadUrl: origin + "/download",
  license: repo + "/blob/master/LICENSE",
  isAccessibleForFree: true,
  offers: { "@type": "Offer", price: "0", priceCurrency: "USD" },
  publisher,
};

type Trail = { name: string; path: string };
export function breadcrumbs(...links: Trail[]) {
  const pages = [{ name: "LovelyGit", path: "/" }, ...links];
  return {
    "@type": "BreadcrumbList",
    itemListElement: pages.map(({ name, path }, index) => ({
      "@type": "ListItem", position: index + 1, name,
      item: new URL(path, origin).href,
    })),
  };
}

export function StructuredData({ items }: { items: object[] }) {
  const json = JSON.stringify({ "@context": "https://schema.org", "@graph": items });
  return <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: json.replaceAll("<", "\\u003c") }}/>;
}
