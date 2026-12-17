import type { MetadataRoute } from "next";

export default function manifest(): MetadataRoute.Manifest {
  return {
    name: "LovelyGit",
    short_name: "LovelyGit",
    description: "Download LovelyGit and explore the desktop Git client documentation.",
    lang: "en",
    start_url: "/",
    scope: "/",
    display: "browser",
    background_color: "#06080f",
    theme_color: "#06080f",
    icons: [
      { src: "/icons/icon-192.png", sizes: "192x192", type: "image/png", purpose: "any" },
      { src: "/icons/icon-512.png", sizes: "512x512", type: "image/png", purpose: "any" },
      { src: "/icons/maskable-192.png", sizes: "192x192", type: "image/png", purpose: "maskable" },
      { src: "/icons/maskable-512.png", sizes: "512x512", type: "image/png", purpose: "maskable" },
    ],
  };
}
