# LovelyGit component workshop

Run these commands in `LovelyGit/Frontend` after installing the pinned dependencies with `pnpm install --frozen-lockfile`. Generate frontend contracts first if the current revision includes the `generate:csharp-types` script.

```sh
pnpm storybook
```

Open [Storybook](http://localhost:6006). **Reference → Component index** lists first-party React component exports discovered with the TypeScript compiler. Search by prop or source path. The **Missing direct stories** filter finds exports without a direct `component` declaration. A composed story can exercise several subcomponents.

## Verify a change

| Command | Purpose |
| --- | --- |
| `pnpm storybook:catalog` | Refresh the generated reference after changing props, exports or stories. |
| `pnpm storybook:reference` | Update the Source pages after changing TSX files. Remove obsolete pages for deleted components. |
| `pnpm storybook:check` | Fail on a stale, missing or orphaned source reference. |
| `pnpm storybook:types` | Check story arguments, decorators and assertions separately from the shipping build. |
| `pnpm storybook:build` | Create a static workshop in `storybook-static`. |
| `pnpm exec playwright install chromium` | Install the browser used for the story suite. |
| `pnpm test:stories` | Run interaction tests and axe accessibility checks in headless Chromium. |

To use installed Chrome, set `STORYBOOK_BROWSER_CHANNEL=chrome` for the story test process. The setup uses the app stylesheet and motion components. Check keyboard focus and review incomplete axe findings manually. Verify desktop integration separately.

## Add a story

1. Import the real component into a feature folder here. Set `component` in typed metadata and explain its purpose, constraints, and keyboard behavior in the docs description.
2. Provide deterministic arguments for ordinary, busy, empty and error states as applicable. Keep simulated repositories in memory. Never use a real working tree.
3. Use a story's `play` function with the supplied `canvas` and `userEvent`. Query by accessible role and name. Verify the outcome and any action that must remain unavailable. Reuse the assertions in [checks.ts](checks.ts).
4. For a portal, query the owning document and exercise the trigger and dismissal. Keep each Base UI child under its required parent. Restore focus and reset state between stories.

Automatic checks catch a subset of accessibility problems. Manually review focus order, screen reader announcements, zoom, contrast, high-contrast mode, and reduced motion.
