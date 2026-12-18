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

export function StructuredData({ path, items }: { path: string; items: object[] }) {
  const json = JSON.stringify({ "@context": "https://schema.org", "@graph": items });
  // OpenNext can render from the React tree instead of the post-processed HTML.
  // React hoists these links to the head and updates them on client navigation.
  return (
    <>
      <link rel="alternate" type="text/plain" href="/llms.txt" title="LLM-readable site summary"/>
      <link rel="alternate" type="text/markdown" href={(path === "/" ? "/index" : path) + ".md"}
        title="Markdown version of this page"/>
      <script type="application/ld+json" dangerouslySetInnerHTML={{ __html: json.replaceAll("<", "\\u003c") }}/>
    </>
  );
}
