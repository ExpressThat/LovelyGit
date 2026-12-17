import Fuse from "fuse.js";

export type Entry = { title: string; heading: string; body: string; aliases: string; href: string };

function clean(text: string) {
  return text.normalize("NFKD").toLowerCase().replace(/\p{Mark}/gu, "")
    .replace(/[^a-z0-9]+/g, " ").trim();
}

export function buildSearch(pages: Entry[]) {
  const postings = new Map<string, Map<number, number>>();
  const labels = pages.map(page => clean(page.title + " " + page.heading));
  pages.forEach(({ title, heading, body, aliases }, id) => {
    function index(field: string, weight: number) {
      for (const word of clean(field).split(" ")) {
        if (!word) continue;
        const matches = postings.get(word) ?? new Map<number, number>();
        matches.set(id, Math.max(weight, matches.get(id) ?? 0));
        postings.set(word, matches);
      }
    }
    index(body, 2);
    index(title, heading ? 5 : 13);
    index(aliases, 8);
    index(heading, 12);
  });
  const words = new Fuse([...postings.keys()], {
    includeScore: true, ignoreLocation: true, threshold: 0.43,
  });
  const stopWords = new Set(["a", "the", "an", "do", "i", "to", "how", "my", "in", "is", "on", "and", "can", "by", "with"]);
  return (query: string) => {
    const phrase = clean(query);
    if (!query.trim()) return pages.filter(p => !p.heading).slice(0, 7);
    const tokens = [...new Set(phrase.split(" ").filter(t => t && !stopWords.has(t)))];
    if (tokens.length > 1 && tokens.includes("git")) tokens.splice(tokens.indexOf("git"), 1);
    if (!tokens.length) return [];
    let totals: Map<number, number> | undefined;
    for (const term of tokens) {
      const matches = new Map<number, number>();
      const known = postings.has(term);
      // A swap costs two edits in Bitap, which is too strict for short commands like "push".
      const swaps = new Set<string>();
      if (!known && term.length >= 3) {
        for (let i = 1; i < term.length; i++) {
          const word = term.slice(0, i-1) + term[i] + term[i-1] + term.slice(i+1);
          if (postings.has(word)) swaps.add(word);
        }
      }
      const candidates = [...swaps].map(item => ({item, score: 0}));
      for (const { item, score = 0 } of [...candidates, ...words.search(term)]) {
        const exact = term === item;
        const transposed = swaps.has(item);
        const prefix = item.startsWith(term);
        if (!transposed && !prefix && (term.length < 3 || score > (term.length < 5 ? .34 : .43))) continue;
        const relevance = exact || transposed ? 1 : prefix ? .76 : (known ? .08 : .72) * (1 - score);
        for (const [id, weight] of postings.get(item)!) {
          if (totals && !totals.has(id)) continue;
          const value = weight * relevance + (exact ? 12 : transposed ? 9 : prefix ? 5 : 0);
          matches.set(id, Math.max(matches.get(id) ?? 0, value));
        }
      }
      if (!matches.size) return [];
      // All words must match the same section, regardless of word order.
      if (totals) {
        for (const [id, value] of matches) matches.set(id, (totals.get(id) ?? 0) + value);
      }
      totals = matches;
    }
    if (!totals) return [];
    const rank = (id: number) => totals.get(id)! + (labels[id].includes(phrase) ? 15 : 0);
    return [...totals.keys()]
      .sort((a, b) => rank(b) - rank(a) || a - b).slice(0, 15).map(id => pages[id]);
  };
}
