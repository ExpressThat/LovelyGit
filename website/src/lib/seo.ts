import type { Metadata } from "next";
import { origin } from "./product";

type Preview = {
  title: string;
  description: string;
  path: string;
  card: string;
  alt: string;
  section?: string;
};

export const home = {
  title: "LovelyGit — A desktop Git client for Windows, macOS and Linux",
  description: "Explore Git history, stage individual lines and manage branches with LovelyGit, a free, open-source desktop app for Windows, macOS and Linux.",
  path: "/",
  card: "home",
  alt: "LovelyGit — A Git client you’ll love. Branches, tags and commits in the Aurora graph.",
};

export const download = {
  title: "Download LovelyGit for Windows, macOS and Linux",
  description: "Get the free LovelyGit desktop Git client. Choose a Windows installer, macOS package or Linux AppImage for x64 or ARM64.",
  path: "/download",
  card: "download",
  alt: "Download LovelyGit for Windows, macOS and Linux. The side-by-side diff and commit editor.",
};

export const benchmarks = {
  title: "LovelyGit performance benchmarks for large Git repositories",
  description: "See how quickly LovelyGit opens repositories, displays commit graphs and switches tabs. Explore Windows benchmarks, memory use and comparisons with Git.",
  path: "/performance",
  card: "benchmarks",
  alt: "LovelyGit performance benchmarks alongside the desktop commit graph.",
};

export function socialImage(card: string) {
  return origin + "/social/" + card + ".png";
}

export function pageMetadata({ title, description, path, card, alt, section }: Preview): Metadata {
  const url = new URL(path, origin).href;
  const image = socialImage(card);
  return {
    title: { absolute: title },
    description,
    alternates: { canonical: url },
    robots: {
      index: true, follow: true,
      googleBot: { "max-image-preview": "large", "max-snippet": -1, "max-video-preview": -1 },
    },
    openGraph: {
      ...(section ? { type: "article", section } : { type: "website" }),
      title, description, url,
      siteName: "LovelyGit",
      locale: "en_GB",
      images: [{ url: image, secureUrl: image, type: "image/png", width: 1200, height: 630, alt }],
    },
    twitter: {
      card: "summary_large_image",
      title, description,
      images: [{ url: origin + "/social/" + card + "-x.png", alt }],
    },
  };
}

export const siteMetadata: Metadata = {
  metadataBase: new URL(origin),
  title: "LovelyGit",
  applicationName: "LovelyGit",
  publisher: "ExpressThat",
  creator: "ExpressThat",
  icons: {
    icon: [
      { url: "/favicon.ico", type: "image/x-icon", sizes: "16x16 24x24 32x32 48x48 64x64 128x128 256x256" },
      ...[16,32,48,96].map(width => ({
        url: `/icons/icon-${width}.png`, sizes: `${width}x${width}`, type: "image/png",
      })),
      { url: "/favicon.svg", type: "image/svg+xml", sizes: "any" },
    ],
    apple: [120, 152, 167, 180].map(width => ({
      url: width === 180 ? "/apple-touch-icon.png" : `/icons/apple-touch-icon-${width}.png`,
      type: "image/png", sizes: `${width}x${width}`,
    })),
    other: { rel: "mask-icon", url: "/icons/pinned.svg", color: "#2775bd" },
  },
  other: {
    "msapplication-TileColor": "#f3f7ff",
    "msapplication-config": "/browserconfig.xml",
    "apple-mobile-web-app-title": "LovelyGit",
  },
};
