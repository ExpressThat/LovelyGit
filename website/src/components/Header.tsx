"use client";

import { usePathname } from "next/navigation";
import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { ArrowUpRight, Download, Menu, X } from "lucide-react";
import { Brand, BadgeIcon } from "./Brand";
import { Search } from "./Search";
import { latestRelease, repo } from "@/lib/product";

export function Header() {
  const path = usePathname();
  const [open, setOpen] = useState(false);
  const toggle = useRef<HTMLButtonElement>(null);
  useEffect(() => {
    setOpen(false);
    const rail = document.querySelector<HTMLElement>(".doc-side");
    const link = rail?.querySelector<HTMLElement>('[aria-current="page"]');
    if (rail && link && link.offsetTop > rail.clientHeight - 60) {
      rail.scrollTop = link.offsetTop - rail.clientHeight / 2;
    }
  }, [path]);
  return (
    <header className="bar" onKeyDown={event => {
      if (open && event.key === "Escape") {
        setOpen(false);
        toggle.current?.focus();
      }
    }} onBlur={event => {
      if (!event.currentTarget.contains(event.relatedTarget)) setOpen(false);
    }}>
      <div className="shell mast">
        <Brand />
        <button className="menu-toggle" ref={toggle} aria-label="Navigation" aria-expanded={open}
          aria-controls="primary" onClick={() => setOpen(!open)}>
          {open ? <X /> : <Menu />}
        </button>
        <nav aria-label="Main" id="primary" className={open ? "open" : ""}
          onClick={() => setOpen(false)}>
          <Link href="/#features">Features</Link>
          <Link href="/performance" aria-current={path === "/performance" ? "page" : undefined}>Performance</Link>
          <Link href="/docs" aria-current={path.startsWith("/docs") ? "page" : undefined}>Documentation</Link>
          <a href={latestRelease}>Releases <ArrowUpRight size={13} /></a>
          <a href={repo} className="mobile-github">GitHub <ArrowUpRight size={13} /></a>
        </nav>
        <div className="actions">
          <Search />
          <a href={repo} className="github"><BadgeIcon name="github" /> GitHub</a>
          <Link href="/download" className="compact button"><Download size={16}/> Download</Link>
        </div>
      </div>
    </header>
  );
}
