import { Activity, ArrowDown, ArrowRight, ArrowUpRight, Download } from "lucide-react";
import Link from "next/link";
import { Fragment } from "react";
import { breadcrumbs, software, StructuredData, website } from "@/components/StructuredData";
import { desktopTimings, ledger, measurements, timing } from "@/lib/benchmarks";
import { origin } from "@/lib/product";
import { benchmarks, pageMetadata, socialImage } from "@/lib/seo";
import "./benchmarks.css";

export const metadata = pageMetadata(benchmarks);

export default function PerformancePage() {
  return (
    <div className="benchmarks">
      <StructuredData path={benchmarks.path} items={[
        breadcrumbs({name:"Performance", path:benchmarks.path}),
        {
          "@type": "WebPage", name: benchmarks.title, description: benchmarks.description,
          url: origin + benchmarks.path, image: socialImage(benchmarks.card),
          about: software, isPartOf: website, citation: [...new Set(measurements.map(m => m.source))],
        },
      ]}/>
      <div className="shell">
        <div className="bench-intro">
          <div>
            <div className="eyebrow"><Activity size={18}/> Performance</div>
            <h1>How <em>fast</em> is LovelyGit?</h1>
            <p>See how long it took to open a repository, draw the first commits and switch tabs. Compare six Git operations with the command line.</p>
            <Link className="line-link" href="/performance#desktop">See desktop timings <ArrowDown size={16}/></Link>
          </div>
          <fieldset className="comparison">
            <legend className="sr">Compare LovelyGit and command-line Git by task</legend>
            <div className="compare-options">
              {measurements.map((item, index) =>
                <Fragment key={item.task}>
                  <input className="sr" type="radio" name="comparison" id={item.task} defaultChecked={index === 0}
                    aria-describedby={item.task+"-result"}/>
                  <label htmlFor={item.task}>{item.task}</label>
                  <figure id={item.task+"-result"}>
                    <figcaption>{item.workload}</figcaption>
                    {(["lovely","git"] as const).map(tool =>
                      <div className="timing" key={tool}>
                        <span>{tool === "lovely" ? "LovelyGit" : "Git CLI"}</span>
                        <b>{timing(item,tool)}</b>
                        <div aria-hidden="true"><i style={{width: (100 * item[tool] / Math.max(item.lovely, item.git)) + "%"}}/></div>
                      </div>
                    )}
                    <p>{"low" in item ? "Bars show the longest run in each range." : "Shorter bars mean less time. Each task has its own scale."}</p>
                  </figure>
                </Fragment>
              )}
            </div>
          </fieldset>
        </div>

        <section className="bench-section" id="desktop">
          <div className="eyebrow">Desktop performance</div>
          <h2 className="headline">From opening a repository to reading a diff</h2>
          <p>These Windows measurements come from the v0.1.0 reports. The first two time the native reader. The other four measure interactions in the desktop app.</p>
          <div className="bench-rows">
            {desktopTimings.map(({name,time,detail}) =>
              <div key={name}>
                <h3>{name}</h3>
                <strong>{time} ms</strong>
                <p>{detail}</p>
              </div>
            )}
          </div>
          <a className="line-link" href={ledger}>View the original measurements <ArrowUpRight size={16}/></a>
        </section>

        <section className="bench-section" id="results">
          <div className="eyebrow">Command-line comparisons</div>
          <h2 className="headline">LovelyGit and Git, side by side</h2>
          <p>These are observations from the v0.1.0 reports. LovelyGit uses Git for these operations. The desktop timer includes the interface work described below. The command-line timer ends when Git finishes. Small differences can vary between runs.</p>
          <div className="bench-rows">
            {measurements.map(item =>
              <div key={item.task}>
                <div><h3>{item.task}</h3><span>{item.workload}</span></div>
                <dl>
                  <div><dt>LovelyGit</dt><dd>{timing(item,"lovely")}</dd></div>
                  <div><dt>Git CLI</dt><dd>{timing(item,"git")}</dd></div>
                </dl>
                <div>
                  <p>{item.detail}</p>
                  <a className="line-link" href={item.source}>{item.task} test report <ArrowUpRight size={15}/></a>
                </div>
              </div>
            )}
          </div>
        </section>

        <section className="bench-section" id="resources">
          <div className="eyebrow">Desktop resources</div>
          <h2 className="headline">From startup to idle</h2>
          <div className="bench-rows">
            <div>
              <h3>First visible content</h3><strong>971.5 ms</strong>
              <p>Median time from launching the packaged app to its first visible content on an NVMe drive. The active repository had 5,001 packed commits and 2,002 files.</p>
            </div>
            <div>
              <h3>Resident memory</h3><strong>183.76 MB</strong>
              <p>With a 20,000-file working tree open, this was the private working set across all seven Windows processes. Counting private pages avoids counting shared memory multiple times.</p>
            </div>
            <div>
              <h3>Idle CPU time</h3><strong>0–15.62 ms</strong>
              <p>CPU time across the same seven processes in two 30-second samples after the app settled. The desktop sent no native messages during either sample.</p>
            </div>
          </div>
          <a className="line-link" href={ledger}>View the desktop measurements <ArrowUpRight size={16}/></a>
        </section>

        <section className="bench-section bench-method">
          <h2 className="headline">Try it on your own repository</h2>
          <p>Start with two disposable copies of the same revision. Use the same Git version and settings, time the same action and check that both runs produce the same result. Record the first run separately from repeat runs.</p>
          <p>Storage, antivirus scans and repository layout all affect the result. Our network tests used local remotes. Over the internet, server response time and bandwidth can dominate the wait.</p>
          <div className="bench-links">
            <Link className="line-link" href="/docs/performance">Read the benchmark guide <ArrowRight size={16}/></Link>
            <Link className="button primary" href="/download"><Download size={17}/>Download LovelyGit</Link>
          </div>
        </section>
      </div>
    </div>
  );
}
