import Link from "next/link";
import { ArrowRight, ArrowUpRight, Construction, Download } from "lucide-react";
import { BadgeIcon } from "@/components/Brand";
import { download, pageMetadata, socialImage } from "@/lib/seo";
import { installer, latestRelease, origin, platforms, repo } from "@/lib/product";
import { breadcrumbs, software, StructuredData } from "@/components/StructuredData";
import "./download.css";

export const metadata = pageMetadata(download);

const notes = {
  win: "Check System type in Settings → System → About. Open the .exe installer for your processor.",
  osx: "Open About This Mac. If Chip shows an Apple M-series chip, use Apple silicon. Open the .pkg to install.",
  linux: "Run uname -m. Use x64 for x86_64 or ARM64 for aarch64. Allow the AppImage to run as a program, then open it.",
};

export default function DownloadPage() {
  return (
    <div className="downloads">
      <StructuredData path={download.path} items={[
        breadcrumbs({ name: "Download", path: download.path }),
        {
          "@type": "WebPage", name: download.title, description: download.description,
          url: origin + download.path, image: socialImage(download.card), mainEntity: software,
        },
      ]}/>
      <div className="shell">
        <a className="line-link" href={latestRelease}>Latest release notes <ArrowUpRight size={16}/></a>
        <h1 className="headline">Download LovelyGit</h1>
        <p>Free and open source. Git and Git LFS included.</p>
        <div role="note" aria-labelledby="early-release" className="early-release">
          <h2 id="early-release"><Construction size={21} aria-hidden="true"/> Early release</h2>
          <p>LovelyGit is in active development. You may still encounter bugs or unexpected behaviour in some Git workflows.</p>
          <p><strong>Back up important work</strong> and review destructive actions carefully, especially before discarding changes or resetting a branch.</p>
          <p><a href={repo + "/issues"}>Share feedback on GitHub</a> to help shape future releases.</p>
        </div>
        <div className="systems">
          {platforms.map(platform =>
            <section key={platform.id}>
              <BadgeIcon name={platform.id} size={35}/>
              <h2>{platform.name}</h2>
              <p>{notes[platform.id]}</p>
              {(["x64", "arm64"] as const).map((arch, i) =>
                <a key={arch} href={installer(platform, arch)} className="button">
                  <span className="sr">Download for {platform.name} </span>
                  {platform.arch[i]}{" "}<span>{i ? "ARM64" : "x64"}</span><Download size={18}/>
                </a>
              )}
            </section>
          )}
        </div>
        <Link href="/docs" className="line-link">Open your first repository <ArrowRight size={18}/></Link>
      </div>
    </div>
  );
}
