"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import Link from "next/link";
import { ArrowUpRight, Search as SearchIcon, X } from "lucide-react";
import type { buildSearch } from "@/lib/search";
import "./search.css";

async function loadSearch() {
  const [{ buildSearch }, response] = await Promise.all([import("@/lib/search"), fetch("/search-index.json")]);
  if (!response.ok) throw Error("Index unavailable");
  return buildSearch(await response.json());
}

export function Search() {
  const panel = useRef<HTMLDialogElement>(null);
  const field = useRef<HTMLInputElement>(null);
  const [query, setQuery] = useState("");
  const [search, setSearch] = useState<ReturnType<typeof buildSearch>>();
  const [failed, setFailed] = useState(false);
  const [slash, setSlash] = useState(true);
  const results = useMemo(() => search?.(query) ?? [], [query, search]);
  async function open() {
    if (document.querySelector("dialog[open]") && !panel.current?.open) return;
    // A queued close event can arrive after the dialog has reopened.
    if (!panel.current?.open) setQuery("");
    panel.current?.showModal();
    field.current?.focus();
    if (search) return;
    setFailed(false);
    try {
      const lookup = await loadSearch();
      setSearch(() => lookup);
    } catch {
      setFailed(true);
    }
  }

  useEffect(() => {
    try { setSlash(localStorage.getItem("slash-search") !== "off"); } catch {}
  }, []);
  useEffect(() => {
    function shortcut(event: KeyboardEvent) {
      if (event.isComposing || event.repeat || event.altKey || event.defaultPrevented) return;
      const modifier = event.metaKey || event.ctrlKey;
      if (modifier && event.key.toLowerCase() === "k") {
        event.preventDefault();
        if (panel.current?.open) panel.current.close();
        else void open();
      } else if (slash && !modifier && event.key === "/" &&
        !(event.target as Element)?.closest("input,textarea,[contenteditable],dialog")) {
        event.preventDefault();
        void open();
      }
    }
    document.addEventListener("keydown", shortcut);
    return () => document.removeEventListener("keydown", shortcut);
  });

  return (
    <>
      <button className="find" onClick={open} aria-label="Search LovelyGit" aria-haspopup="dialog"
        aria-keyshortcuts="Control+k Meta+k">
        <SearchIcon size={17}/><span>Search</span>{slash && <kbd>/</kbd>}
      </button>
      <dialog className="search-panel" ref={panel} aria-label="Search LovelyGit"
        onClick={e => { if (e.target === panel.current) panel.current.close(); }}
        onKeyDown={e => {
          if (e.nativeEvent.isComposing) return;
          const links = [...e.currentTarget.querySelectorAll("a")];
          const at = links.findIndex(a => a === document.activeElement);
          const input = document.activeElement === field.current;
          if (!input && at === -1) return;
          if (input && e.key === "Enter") {
            e.preventDefault();
            links[0]?.click();
          }
          if (e.key === "ArrowDown" || e.key === "ArrowUp") {
            e.preventDefault();
            const next = e.key === "ArrowDown" ? at + 1 : input ? links.length - 1 : at - 1;
            (links[next] ?? field.current)?.focus();
          }
        }}>
        <div className="find-input">
          <SearchIcon size={20}/>
          <input aria-label="Search guides and commands" ref={field} value={query}
            maxLength={120} type="text" autoComplete="off" placeholder="Search guides and commands…"
            onChange={e => setQuery(e.target.value)}/>
          <button aria-label="Close search" onClick={() => panel.current?.close()}><X size={19}/></button>
        </div>
        <div className="matches" key={query}>
          <p role="status">
            {failed ? "Search could not load." : !search ? "Loading guides…" : !query.trim() ? "Start here" :
              results.length ? `${results.length} matching suggestions` : "No matches. Try a shorter phrase or check the spelling."}
          </p>
          {failed && <button className="button compact" onClick={open}>Retry search</button>}
          {results.map(item =>
            <Link href={item.href} prefetch={false} key={item.href} onClick={() => panel.current?.close()}>
              <span>
                <strong>{item.heading || item.title}</strong>
                <span>{item.heading ? item.title : item.body}</span>
              </span>
              <ArrowUpRight size={16}/>
            </Link>
          )}
        </div>
        <div className="find-help">
          <label><input type="checkbox" checked={slash} onChange={e => {
            setSlash(e.target.checked);
            try { localStorage.setItem("slash-search", e.target.checked ? "on" : "off"); } catch {}
          }}/> Use / to search</label>
          <span>↑ ↓ Navigate · Enter Open · Esc Close</span>
        </div>
      </dialog>
    </>
  );
}
