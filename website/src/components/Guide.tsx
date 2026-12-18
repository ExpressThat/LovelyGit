import { ArrowLeft, ArrowRight, ChevronDown, List, BookOpen } from "lucide-react";
import Link from "next/link";
import { notFound } from "next/navigation";
import Markdown from "react-markdown";
import { guides, type Guide } from "@/lib/guides";
import { docsVersion, origin } from "@/lib/product";
import { pageMetadata, socialImage } from "@/lib/seo";
import { breadcrumbs, StructuredData, website } from "./StructuredData";
import { Zoom } from "./Zoom";
import { Screen } from "./Screen";
import "./guides.css";

function Navigation({ current }: { current: Guide }) {
  return (
    <nav className="chapters" aria-label="Documentation">
      {Object.entries(Object.groupBy(guides, g => g.group)).map(([group, pages]) => (
        <div key={group}>
          <p>{group}</p>
          {pages?.map(page => (
            <Link key={page.href} href={page.href} prefetch={false}
              aria-current={current === page ? "page" : undefined}>{page.title}</Link>
          ))}
        </div>
      ))}
    </nav>
  );
}

function Content({ text, lead }: { text: string; lead: boolean }) {
  return (
    <Markdown components={{
      p({ node, children }) {
        return node?.children.some(item => item.type === "element" && item.tagName === "img")
          ? <figure className="shot">{children}</figure>
          : <p>{children}</p>;
      },
      img({ src, alt }) {
        if (typeof src !== "string") return null;
        const name = src.replace("/screens/", "").replace(".png", "");
        return (
          <>
            <Zoom shot={name} alt={alt || ""}>
              <Screen name={name} alt={alt || ""} priority={lead && text.indexOf("![") < 500} />
            </Zoom>
            <figcaption>{alt}</figcaption>
          </>
        );
      },
      a({ href, children }) {
        return href?.startsWith("/")
          ? <Link href={href} prefetch={false}>{children}</Link>
          : <a href={href}>{children}</a>;
      },
    }}>{text}</Markdown>
  );
}

export function guideMetadata(slug: string) {
  const guide = guides.find(g => g.slug === slug);
  if (!guide) notFound();
  return pageMetadata({
    title: guide.title + " — LovelyGit documentation",
    description: guide.summary, path: guide.href, card: slug, section: guide.group,
    alt: guide.title + " in LovelyGit. " + guide.preview.alt,
  });
}

export function GuidePage({ slug }: { slug: string }) {
  const page = guides.find(g => g.slug === slug);
  if (!page) notFound();
  const i = guides.indexOf(page);
  const nav = <Navigation current={page}/>;
  const toc = (
    <nav className="toc" aria-label="On this page">
      <p>On this page</p>
      {page.sections.map(section =>
        <a key={section.anchor} href={"#" + section.anchor}>{section.label}</a>
      )}
    </nav>
  );
  const data = {
    "@type": "TechArticle", headline: page.title,
    description: page.summary, url: origin + page.href,
    mainEntityOfPage: origin + page.href, image: socialImage(slug),
    inLanguage: "en", articleSection: page.group,
    author: website.publisher, publisher: website.publisher,
    isPartOf: website,
  };
  const trail = [{ name: "Documentation", path: "/docs" }];
  if (i) trail.push({ name: page.title, path: page.href });
  return (
    <div className="manual">
      <StructuredData path={page.href} items={[data, breadcrumbs(...trail)]}/>
      <div className="doc-side">
        <Link className="manual-label" href="/docs"><BookOpen size={17}/>Documentation <small>v{docsVersion}</small></Link>
        {nav}
      </div>
      <article className="guide">
        <details className="small-docs" key={slug}>
          <summary><List size={18}/>Browse documentation <ChevronDown size={16}/></summary>
          {toc}{nav}
        </details>
        <div className="eyebrow">{page.group}</div>
        <h1 className="headline">{page.title}</h1>
        <p className="intro">{page.summary}</p>
        <details className="inline-toc"><summary>On this page</summary>{toc}</details>
        {page.sections.map(({ anchor, label, body }, sectionIndex) =>
          <section key={anchor}>
            <h2 tabIndex={-1} id={anchor}>{label}</h2>
            <Content text={body} lead={sectionIndex === 0}/>
          </section>
        )}
        <nav className="pager" aria-label="Adjacent guides">
          {i > 0 && <Link href={guides[i-1].href}><small><ArrowLeft size={14}/>Previous</small>{guides[i-1].title}</Link>}
          {guides[i+1] && <Link href={guides[i+1].href}><small>Next<ArrowRight size={14}/></small>{guides[i+1].title}</Link>}
        </nav>
      </article>
      <div className="doc-right">{toc}</div>
    </div>
  );
}
