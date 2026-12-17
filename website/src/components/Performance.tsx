import { Activity, ArrowRight } from "lucide-react";
import Link from "next/link";
import { desktopTimings } from "@/lib/benchmarks";
import "./performance.css";

export function Performance() {
  return (
    <section id="performance" className="metrics shell">
      <div className="eyebrow"><Activity size={18}/> Performance</div>
      <h2 className="headline">Big histories. Small waits.</h2>
      <p>LovelyGit loads history a page at a time, so you can start exploring while the rest of the repository stays on disk.</p>
      <dl>
        {desktopTimings.map(({name,time,summary}) =>
          <div key={name}>
            <dt>{name}</dt>
            <dd className="metric-value">{time}<small> ms</small></dd>
            <dd>{summary}</dd>
          </div>
        )}
      </dl>
      <div className="metrics-end">
        Windows tests from the v0.1.0 reports. Timings vary by machine and repository.
        <Link className="line-link" href="/performance">Explore all benchmarks <ArrowRight size={16}/></Link>
      </div>
    </section>
  );
}
