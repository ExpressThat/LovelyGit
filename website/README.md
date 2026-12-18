# LovelyGit website

The marketing pages, desktop installers and user manual live in this directory. This is a standalone Next.js App Router project built for Cloudflare Workers with OpenNext. It has its own npm lockfile. It does not need the desktop app, its databases or a GitHub token to run.

Application code lives in [src](./src). The @/ alias resolves to that folder. Static files, tests, scripts and project configuration stay at the website root.

## Local development

Use Node 24. Run these commands from the website directory.

```sh
npm ci
npm run dev
```

Next uses port 3000 by default. To select a port explicitly, run `npm run dev -- --hostname 127.0.0.1 --port 3217`.

- `npm run check` checks TypeScript.
- `npm run build` builds and verifies the OpenNext Worker, compiled configuration and assets. `npm run build:worker` is an alias. Use `npm run preview` to serve the bundle locally.
- `npm run build:next` prepares the assets and builds Next.js alone for `npm start`.
- `npx wrangler deploy --dry-run` checks the bundle and bindings without uploading it.

The adapter recommends a Linux environment such as WSL when developing on Windows. Install dependencies separately for each operating system. Keep each platform’s native binaries with its own install.

## Documentation

Edit the Markdown files in [content](./src/content). Each guide needs one H1, a blank line, a concise summary paragraph and unique H2 sections. The H1 and summary become search and social metadata. Section titles become deep links. Preserve published anchors when renaming headings.

To add a guide, register its import in [lib/articles.ts](./src/lib/articles.ts) and put its slug in the reading order in [lib/guides.ts](./src/lib/guides.ts). The build bundles Markdown as text. There is no runtime dependency on a local content folder. The routes, sidebar, previous and next links, sitemap and [search index](./src/app/search-index.json/route.ts) share this catalogue.

Search runs in the visitor’s browser. The first search loads the built index and Fuse.js. Queries stay on the device. Add user terminology and synonyms in the index route and test representative matches and misspellings in [tests/navigation.spec.ts](./tests/navigation.spec.ts).

## Screenshots

Use CMG with the real desktop app. Follow the repository instructions for session ownership and create a disposable project containing only sample work, fictional authors and example addresses. Check paths, project names, URLs and notifications before publishing. Never add private repository content, profiles, passwords or tokens.

Keep original captures in [public/screens](./public/screens). The home gallery controls belong outside the captures. Markdown images use `![A useful description of the screen](/screens/name.png)`. Put each image in its own paragraph. Add the actual dimensions in [Screen.tsx](./src/components/Screen.tsx) for images that differ from 1323 × 794.

Development and production builds produce responsive WebP and AVIF versions under `public/previews`. Re-run `node scripts/screens.mjs` if you change a screenshot while the development server is running.

The viewer requests a fitted image through the OpenNext image endpoint when opened. The Worker uses its Cloudflare Images binding for that request. Only local PNGs under `/screens/` are eligible. The original size control loads the untouched PNG directly. A failed transformation also falls back to the original. Review image transformation availability and usage in the target Cloudflare account before deployment.

## Desktop logo and icons

The files in [public](./public) ship with the website. Run `npm run icons` from this folder after an app branding change and include the results in the same commit. Normal website builds can run without the desktop project. The icon generator and identity tests need the complete repository.

| File | Source and use |
| --- | --- |
| [favicon.ico](./public/favicon.ico) | Exact Windows application ICO, containing 16, 24, 32, 48, 64, 128 and 256px icons |
| [favicon.svg](./public/favicon.svg) | Self-contained SVG embedding the original raster artwork at 192px |
| [icons](./public/icons) | Browser PNGs at 16, 32, 48 and 96px, including the desktop WebView’s exact 32px favicon |
| [apple-touch-icon.png](./public/apple-touch-icon.png) | Opaque 180px home screen image, with 120, 152 and 167px versions in the icons directory |
| [pinned.svg](./public/icons/pinned.svg) | Monochrome Safari mask traced from the app logo’s alpha channel |
| [manifest](./src/app/manifest.ts) | Regular and maskable 192 and 512px icons |
| [browserconfig.xml](./public/browserconfig.xml) | Windows square tiles at 70, 150 and 310px |

The header, footer and share cards pair the transparent [heart and branches](./public/icons/brand.png) with the name in live type. The generator isolates the symbol from [the desktop master](../LovelyGit/Assets/LovelyGit.png) so the name appears only once. Browser and operating system icons retain the full artwork.

## Performance results

The homepage and [/performance](./src/app/performance/page.tsx) share [the benchmark data](./src/lib/benchmarks.ts). The detailed page pairs the LovelyGit desktop with command-line Git. Each row links to the versioned test report. Preserve reported ranges, approximations, cache state and timing boundaries when adding results. Check the source for both times and update the independent expected values in [the comparison tests](./tests/performance.spec.ts).

The performance page uses the social card key `benchmarks`. The key `performance` belongs to the benchmark guide at `/docs/performance`.

## Search and link previews

### Machine-readable pages

The Worker build publishes [llms.txt](https://www.lovelygit.com/llms.txt), [llms-full.txt](https://www.lovelygit.com/llms-full.txt) and one Markdown alternative per sitemap URL. The homepage uses `/index.md`, the guide index uses `/docs.md` and other pages append `.md` to their published paths. Use `npm run build` and `npm run preview` to check these files locally. The plain Next development server does not serve the generated Worker assets.

[The build script](./scripts/agentmarkup.mjs) runs the public `processNextBuildOutput` API from `@agentmarkup/next` after prerendering. It reads the sitemap and existing JSON-LD to build the directory. Guides use their original Markdown with absolute local links and a quoted summary. The adapter converts marketing pages from HTML, validates existing structured data and generates both indexes and the canonical Link headers. A missing page or incomplete index fails the build.

[StructuredData](./src/components/StructuredData.tsx) renders the discovery links alongside the existing schema graph. This keeps them available when OpenNext renders from React and when users navigate between pages. The existing robots route continues to allow crawlers and advertise the sitemap.

The Worker build copies the generated files from `.next/public` to `.open-next/assets` after bundling. Cloudflare uses the generated `_headers` for static files and Next sets the equivalent Content-Signal on Worker responses. [Site policy](./src/lib/site.mjs) permits search, AI retrieval and training. Review any policy change against both response types with [the agent tests](./tests/agents.spec.ts).

### Social cards

Each indexable page has a canonical URL, title, description, structured data, Open Graph metadata and a large X card. The sitemap lists the landing page, downloads, performance results and every guide. The internal search index has a noindex response header.

The [social image route](./src/app/social/%5Bfile%5D/route.ts) renders PNGs on demand. Open `/social/home.png` for the 1200 × 630 card or `/social/home-x.png` for the 1200 × 600 card. Replace `home` with `download` or a guide slug. The documentation landing page uses `start`. A matching screenshot filename takes priority over the first screenshot in the guide. Keep its Markdown alt text accurate.

The Worker loads approved assets through ASSETS. Cloudflare Images resizes the desktop screenshot to 570px wide. Next ImageResponse combines it with the logo, locally packaged Geist fonts and page title. If resizing fails, the renderer can scale the source capture directly. Local Next servers read files directly. Use the Wrangler preview to exercise the binding and cache.

Successful images are cached for an hour in the browser and up to a day in the Worker cache, keyed by deployment version and filename. Query parameters cannot change the content. Unknown cards return 404. A rendering failure returns a retryable 503. Neither error is cached. The build prepares shared fonts and responsive screenshots only.

After deployment, verify a public link from each page type in the Facebook Sharing Debugger and LinkedIn Post Inspector and check an X post preview. External platforms can cache a previous image independently of the Worker.

## Verification

```sh
npm run build
npx playwright install chromium --only-shell
npm test
```

Playwright starts Wrangler on port 8787. To use a running local Worker instead, set `SITE_URL` to its loopback URL. Keep the canonical domain first in Wrangler’s routes because local previews use it as the host. Playwright also starts the built Next.js server on port 8788 to exercise all five alias host headers without following redirects to the public site.

The tests check the sitemap and internal links, package URLs, guide images, keyboard focus, dialog dismissal, search and recovery, and responsive layouts. They run axe at both narrow and wide widths. Retain the original captures when investigating viewport-specific issues.

To audit the production output with an installed Chrome browser, start `npm run preview` and run `npm run audit:pages` in a second terminal. This command visits every sitemap URL using mobile and desktop Lighthouse settings. It prints a JSON record per run and exits unsuccessfully if any category falls below 100. For a single page use `node scripts/lighthouse.mjs /docs/history`.

Lighthouse scores vary with the machine, competing processes and network conditions. Also review the site with screen readers, high contrast, keyboard-only navigation, browser zoom and text enlargement before a public release. Automated tests cannot establish full accessibility.

## Publishing

For Cloudflare Workers Builds, use these settings.

| Setting | Value |
| --- | --- |
| Root directory | `website` |
| Build command | `npm run build` |
| Deploy command | `npx wrangler deploy` |

The [OpenNext config](./open-next.config.ts) calls `npm run build:next` internally. Keep this separate from the outer build to avoid recursion. A plain Next.js build leaves Wrangler without the compiled OpenNext config. Look for `OpenNext configuration, Worker and static assets verified.` in the build log before deployment starts.

[wrangler.jsonc](./wrangler.jsonc) targets the Worker `lovelygit-website`. The canonical host is `www.lovelygit.com`. The bare `lovelygit.com` domain and both forms of `lovelygit.net` and `lovelygit.org` redirect permanently to the same path and query on the canonical host. The host redirects are defined in [next.config.ts](./next.config.ts). Check for conflicting Cloudflare redirects before deploying. A rule sending www back to the bare domain would cause a loop. Review existing DNS records, Worker routes and the active Cloudflare account before deploying custom domains. The zones need to be available in that account.

Use `npx wrangler login` and `npx wrangler whoami` for local deployment. When ready, `npm run deploy` builds the Worker and deploys its configured routes. Keep credentials outside source control. Invocation logging is enabled under `observability.logs`. Review account retention and access to request logs before going live.

Release notes and all six downloads use [GitHub’s latest release links](https://docs.github.com/en/repositories/releasing-projects-on-github/linking-to-releases). Before publishing a release as Latest, confirm it includes the x64 and ARM64 packages for all three platforms. Keep the asset names in [product.ts](./src/lib/product.ts) stable. GitHub resolves these URLs when a visitor clicks, so a new version needs no website rebuild. A missing or renamed asset will break its download link.

Update `docsVersion` when you verify the manual and screenshots against a new desktop release. Keep benchmark citations pinned to the revision measured. After deployment verify HTTPS, redirects, links and structured data on the public hosts and submit https://www.lovelygit.com/sitemap.xml to search engines.

## Credits

The site uses Geist and Instrument Serif through Fontsource, Lucide icons and Font Awesome Free brand icons. Their licenses ship with the respective packages. See [Font Awesome Free licensing](https://fontawesome.com/license/free) for attribution and trademark terms.
