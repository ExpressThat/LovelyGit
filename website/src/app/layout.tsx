import type { Viewport } from "next";
import Link from "next/link";
import { ArrowUpRight } from "lucide-react";
import localFont from "next/font/local";
import "@fontsource/instrument-serif/latin-400-italic.css";
import "./globals.css";
import { Header } from "@/components/Header";
import { Brand } from "@/components/Brand";
import { repo } from "@/lib/product";
import { siteMetadata } from "@/lib/seo";

const geist = localFont({
  src: "../../node_modules/@fontsource-variable/geist/files/geist-latin-wght-normal.woff2",
  weight: "100 900", display: "swap", variable: "--geist",
});

export const metadata = siteMetadata;
export const viewport: Viewport = { themeColor: "#06080f", colorScheme: "dark" };
export default function Layout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en" className={geist.variable}>
      <body>
        <a className="skip" href="#main">Skip to content</a>
        <Header />
        <main id="main">{children}</main>
        <footer>
          <div className="shell end">
            <Brand />
            <p className="publisher">An <strong>ExpressThat</strong> product</p>
            <nav aria-label="Footer">
              <Link href="/docs">Documentation</Link>
              <a href={repo + "/issues"}>Report an issue</a>
              <a href={repo + "/blob/master/LICENSE"}>MIT License</a>
            </nav>
            <div className="credits">
              <span>© ExpressThat</span>
              <p className="credit">
                Built by{" "}
                <a href="https://www.rosssearle.com/">
                  Ross Searle <ArrowUpRight size={14} aria-hidden="true"/>
                </a>
              </p>
            </div>
          </div>
        </footer>
      </body>
    </html>
  );
}
