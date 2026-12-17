import Link from "next/link";
export default function Missing() {
  return (
    <div className="shell" style={{ paddingBlock: 96 }}>
      <h1 className="headline">Page not found</h1>
      <p style={{ marginBlock: 22 }}>Try searching for a command or browsing the guides.</p>
      <Link className="line-link" href="/docs">Browse LovelyGit documentation →</Link>
    </div>
  );
}
