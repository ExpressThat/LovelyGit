import Link from "next/link";
import { ArrowRight, ArrowUpRight, BookOpen, ChevronRight, Download, GitBranch, Keyboard, Layers, ScanLine, GitPullRequest, Paintbrush } from "lucide-react";
import { BadgeIcon } from "@/components/Brand";
import { Preview } from "@/components/Preview";
import { Performance } from "@/components/Performance";
import { Orbit } from "@/components/Orbit";
import { latestRelease, repo } from "@/lib/product";
import { home, pageMetadata } from "@/lib/seo";
import { software, StructuredData, website } from "@/components/StructuredData";
import "./home.css";

export const metadata = pageMetadata(home);

const features = [
  { icon: GitBranch, name: "Follow a branch", href: "history",
    copy: "Follow a merge back to its parents. Select a commit to see the files, author and exact changes in context." },
  { icon: ScanLine, name: "Stage just one line", href: "staging",
    copy: "Keep the fix and the refactor in separate commits. Stage a line, a hunk or a whole file from the same diff." },
  { icon: Keyboard, name: "Switch projects in seconds", href: "shortcuts",
    copy: "Open the command palette and type @ followed by a name or path to jump straight to another repository." },
  { icon: Layers, name: "Set work aside", href: "stashes",
    copy: "Stash only the files you choose. Inspect the changes later and restore them on a new branch if plans change." },
  { icon: GitPullRequest, name: "Bring changes together", href: "branches",
    copy: "Compare branches, merge or rebase. Resolve conflicts in LovelyGit or open your preferred merge tool." },
  { icon: Paintbrush, name: "Make it yours", href: "appearance",
    copy: "Pick separate palettes for day and night, then fine-tune your accent, interface font and code font." },
];

export default function Home() {
  return (
    <div className="home">
      <StructuredData path={home.path} items={[website, software]} />
      <section className="hero shell">
        <Orbit />
        <a href={latestRelease} className="release"><i/> LovelyGit <span/> Latest release notes <ChevronRight size={14}/></a>
        <h1>A Git client you’ll <em>love.</em></h1>
        <p>See your history, stage changes line by line, and manage branches in a fast, open-source desktop app.</p>
        <div className="cta">
          <Link className="button primary" href="/download"><Download size={19}/> Download LovelyGit</Link>
          <Link className="button" href="/docs"><BookOpen size={18}/> Read the docs</Link>
        </div>
        <div className="platforms">
          <BadgeIcon name="win" size={14}/>Windows{" "}
          <BadgeIcon name="osx" size={16}/>macOS{" "}
          <BadgeIcon name="linux" size={16}/>Linux
        </div>
      </section>
      <Preview />
      <Performance />
      <section className="features shell" id="features">
        <div className="eyebrow"><GitBranch size={17}/> Features</div>
        <h2 className="headline">From first branch to final merge.</h2>
        <div className="feature-grid">
          {features.map(({ icon: Icon, name, copy, href }) =>
            <Link key={href} href={`/docs/${href}`}>
              <Icon strokeWidth={1.6} size={26}/>
              <h3>{name}<ArrowUpRight size={16} /></h3>
              <p>{copy}</p>
            </Link>
          )}
        </div>
      </section>
      <section className="open-source shell">
        <div>
          <div className="eyebrow"><BadgeIcon name="github" size={17}/> MIT licensed</div>
          <h2 className="headline">Free and open source.</h2>
          <p>LovelyGit reads Git objects and commit history with its own native parser and uses Git for operations like merges and rebases. Explore the code, report a bug or help shape the next release.</p>
          <a href={repo} className="line-link">View on GitHub <ArrowUpRight size={17}/></a>
        </div>
        <div className="quick">
          <h3>Get started</h3>
          {[["Open or clone a repository", "/docs"], ["Make your first commit", "/docs/staging"], ["Learn the keyboard shortcuts", "/docs/shortcuts"]].map(([name, href]) =>
            <Link key={name} href={href}>{name} <ArrowRight size={17}/></Link>
          )}
        </div>
      </section>
    </div>
  );
}
