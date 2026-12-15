# Switching repositories from the command palette

**Switch saved repositories by name or path from the command palette** follows `170cabfd`.

## Search cost

The original filter built a combined lowercase string from every command label, description and keyword list for every query. The new filter normalizes text on the first search and keeps one string per searched item in a weak map. Replacing the list releases the old entries for garbage collection once their items are no longer referenced. The empty query bypasses the index.

The `@` search checks repository names and paths only. Three arrays group exact names, prefixes and remaining matches in one pass. The filter allocates those arrays and a combined result for each nonempty repository query. It performs no filesystem reads and does not start Git.

### Local measurements

The fixture in `LovelyGit/Frontend/src/components/CommandPalette/paletteFilter.test.ts` contains 1,000 entries. Its ten queries narrow from `w` to `workspace/project-999`. Each sample runs the sequence ten times over the same items and counts 71,230 returned matches. The table shows the median of nine samples on Windows. A standalone Node 24.15.0 comparison used the previous string-building filter with the same items as the new filter.

| 100 successive queries | Vitest | Standalone Node |
| --- | ---: | ---: |
| Previous general search | 15.48 ms | 16.15 ms |
| Current general search | 4.31 ms | 3.04 ms |
| Current repository search with `@` | Unmeasured | 2.47 ms |

These timings measure warm filtering. They exclude dialog startup, rendering and opening a repository. The test asserts the result counts, paths and ordering without imposing a hardware-specific deadline.

## Interaction checks

- The 1,000-repository Storybook scenario scrolls to the end, updates a query with the same first result, then wraps to the last result with Arrow Up. The first implementation left the new selection outside the viewport when the result index stayed at zero. The virtual list now follows changes to both the index and the result set.
- The palette keeps the selected ID when tabs reorder. If the selected item disappears, Enter waits for a new selection. Tests cover input composition, empty results, list retries, selection failure and focus restoration.
- In the 960 × 720 Windows desktop app, CMG opened the palette and switched between three disposable repositories. `@Harbor` ranked Harbor ahead of Harbor Docs, `@guides/harbor` selected Harbor Docs by its Windows path, and `@settings` selected the repository without opening Settings. Escape returned focus to the palette trigger. The app reported no page or error-console failures.
- The CMG shortcut command sent K with the Control flag unset. A synthetic key event with Control set verified the app handler. Physical shortcut delivery and screen-reader speech still need manual verification.
