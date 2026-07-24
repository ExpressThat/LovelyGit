# Commit Details Declared-Encoding Audit

## Scope

This pass stayed within Commit Details and its native commit parser. It used a
disposable two-commit repository whose newest raw commit declares
`encoding ISO-8859-1`.

The declared subject is `Café résumé déjà vu`; its body is
`Crème brûlée remains readable`.

## Finding

LovelyGit decoded every commit message as UTF-8. Git graph rows and Commit
Details therefore rendered Latin-1 bytes as replacement characters. Commit
Details also persisted the corrupted strings, so correcting only the parser
left an existing details-cache entry visibly broken.

## Decision

- Recognize Git's common `ISO-8859-1`, `ISO8859-1`, `latin1`, and `latin-1`
  declarations without loading a code-page provider or launching Git.
- Keep UTF-8 as the default and as the safe fallback for unknown declarations.
- Decode from the existing object buffer; no temporary byte arrays are created.
- Split header parsing by responsibility so authored files stay below 250 lines.
- Advance the transient cache schema from 8 to 9 so persisted, incorrectly
  decoded Commit Details entries cannot survive the parser correction.

## Automated Evidence

`GitCommitEncodingParserTests` covers:

- all supported aliases;
- subject-only graph parsing;
- unknown-declaration fallback;
- a declaration at the beginning of a synthetic header.

The focused gate passes eight tests, including the existing parser allocation
and latency contract.

## Native Evidence

The compiled WebView2 app was exercised through CMG at widths 520, 700, 900,
and 1440. At every size:

- the graph row and Commit Details show the exact subject;
- the marker-free body shows the exact message text;
- accessible text contains the decoded subject and body;
- page-error and error-console gates are clean.

At 520 pixels, both Copy Subject and Copy Message were also read back from the
browser clipboard. They preserved the accented text and contained no Unicode
replacement character.

Screenshots are stored under
`artifacts/commit-details-latin1-after-{520,700,900,1440}.png`.

## Performance Evidence

On the same machine and runner, an archived `HEAD` control parsed 200,000
ordinary graph commits in 273.59 ms. The retained encoding-aware parser took
357.38 ms, or approximately 0.42 microseconds more per commit. Both allocate
exactly 368 bytes per commit.

Several eager header/body scan variants measured 363.17-415.65 ms and were
removed. The remaining CPU cost is explicit in `PERFORMANCE.md`; correctness
was not traded away, and no memory regression was accepted.
