# AGENTS.md

## Visual Testing
- Use CMG from `C:\CMG\CMG.exe` for visual checks of the real LovelyGit desktop app, not a plain browser-only `localhost` session.
- Use CMG for every WebView-hosted LovelyGit interaction. Use Windows Computer Use only when the workflow opens a native operating-system dialog that CMG cannot inspect or drive; do not substitute Computer Use for ordinary app UI testing.
- Treat the shipped release skill `C:\CMG\SKILL.md` as the CMG usage contract. Do not inspect or depend on CMG source internals for normal LovelyGit testing guidance.
- When debugging, set `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--remote-debugging-port=9333` in the Debug/launch profile environment before starting LovelyGit. For this repo's `http` profile, add it beside `ASPNETCORE_ENVIRONMENT` in `LovelyGit/Properties/launchSettings.json`, or set the same variable in the IDE's debug environment UI.
- Visual-test launches should keep the native LovelyGit window visible unless the user explicitly asks for an offscreen/minimized run.
- Use a larger visible window for dense workflows such as merge conflict resolution; the helper accepts `-Width` and `-Height` and defaults visual-test launches to a larger size than normal app startup.
- Prefer the helper script over direct foreground `dotnet run`; it sets WebView2 remote debugging and rebuilds the debug app as `WinExe` while leaving the app window visible:
  `powershell -NoProfile -ExecutionPolicy Bypass -File C:/Projects/LovelyGit/scripts/Start-LovelyGitVisualTest.ps1 -UseDotNetRun`
- Launch the compiled WebView2 app with remote debugging enabled through the same helper:
  `powershell -NoProfile -ExecutionPolicy Bypass -File C:/Projects/LovelyGit/scripts/Start-LovelyGitVisualTest.ps1`
- The visual-test helper records the exact process it launches. Reuse its healthy tracked instance by default, pass `-Restart` when a clean relaunch is required, and stop it with `scripts/Stop-LovelyGitVisualTest.ps1`. Never broadly kill LovelyGit, `dotnet`, or WebView2 processes; an untracked instance must be handled explicitly by the user.
- Confirm the WebView2 target is available with `Invoke-WebRequest -UseBasicParsing http://127.0.0.1:9333/json`; the target title should be `LovelyGit` and the URL should be `http://localhost:5000/`.
- Attach CMG to the running WebView2 app before driving it so CMG installs page diagnostics automatically:
  `C:/CMG/CMG.exe browser app attach --port 9333`
- Drive the attached app with CMG using the selected app target when available, for example `C:/CMG/CMG.exe browser control tabs list`, `C:/CMG/CMG.exe browser control script --file artifacts/lovelygit-app-graph.cmgscript --gif artifacts/lovelygit-app-graph.gif`, or `C:/CMG/CMG.exe browser control script --inline "screenshotPage output=\"artifacts/app.png\""`. If the selected app target is not honored by the current shell session, use the explicit debug-port form for every command, for example `C:/CMG/CMG.exe browser --port 9333 control tabs list`.
- Prefer `browser control script --file <path>` for multi-step user journeys and `cmg run <path> --report-json artifacts/<name>.json --trace artifacts/<name>-trace` for repeatable flow tests that need structured reports, retries, traces, or per-test GIFs.
- Use CMG rich/provider locators such as `getByRole=button|Save`, `getByLabel=Repository path`, `getByTitle=...`, and `getByText=...` where possible so visual checks also pressure accessible names. Quote locators that contain spaces.
- User-like CMG actions such as `click`, `type`, `clear`, `hover`, `select`, and `dragAndDrop` do not scroll automatically; add `scrollIntoView`, `scrollTo`, `scrollBy`, or `wheel` before interacting with off-viewport content.
- CMG now arms console and page-error diagnostics automatically when `browser launch`, `browser app launch`, or `browser app attach` succeeds. Do not require `captureConsole` or `capturePageErrors` for new workflows; they are deprecated compatibility aliases that only ensure capture is installed and do not clear existing captured entries.
- After risky UI actions, inspect captured diagnostics before gating:
  `C:/CMG/CMG.exe browser control events pageErrors listPageErrors`
  `C:/CMG/CMG.exe browser control events console listConsole --level error`
- When using the explicit debug-port form, keep that form for diagnostics too:
  `C:/CMG/CMG.exe browser --port 9333 control events pageErrors listPageErrors`
  `C:/CMG/CMG.exe browser --port 9333 control events console listConsole --level error`
- To diagnose a crash after an interaction, positive waits can still print one matching diagnostic:
  `C:/CMG/CMG.exe browser control events pageErrors wait "." --match regex --timeout 1000`
  `C:/CMG/CMG.exe browser control events console wait "." --level error --match regex --timeout 1000`
- For normal visual-test gates, after the interaction and screenshot, assert no captured frontend failures:
  `C:/CMG/CMG.exe browser control events pageErrors expectNoPageError --timeout 250`
  `C:/CMG/CMG.exe browser control events console expectNoConsole --level error --timeout 250`
- CMG diagnostics are forward-only from launch/attach/arming time; events that happened before CMG attached cannot be recovered. If a crash happened before attach, reproduce it after `browser app attach`.
- Use `accessibilitySnapshot` or `expectAccessible` when validating dialogs, context menus, custom controls, or regressions in keyboard/label behavior, and save the JSON under `artifacts/` when it is useful evidence.
- Prefer assertions against visible app UI such as `COMMIT MESSAGE`, `HASH`, `AUTHOR`, repository tabs, details panels, and working-tree controls; the new-tab `Open Repo` button only appears when no current repository is selected.
- Save screenshots/GIFs under `artifacts/` and inspect screenshots before reporting visual success. If the app shows `Missing file: index.html`, it was launched from the wrong working directory.
- Never use the LovelyGit working repository, one of its branches/worktrees, or another user-owned repository as a CMG or Git workflow test repository, including for a journey intended to be read-only. A UI bug, stale selection, or accidental action could mutate it. Do not add or select `C:\Projects\LovelyGit` in automated app journeys.
- Run every CMG Git workflow against a purpose-built disposable repository under `artifacts/` or the operating system's temporary directory. Seed it with isolated test commits, give the journey exclusive ownership, verify the expected Git state directly, and remove it from LovelyGit and disk after the journey. Never switch branches, create commits or branches, rebase, reset, merge, cherry-pick, stash, discard changes, or otherwise alter a real repository merely to exercise the UI.

## Project Shape
- `LovelyGit.slnx` includes the .NET 10 Web SDK desktop app, `LovelyGit.BLiteGenerators`, and `LovelyGit.Tests`. The app treats warnings as errors and enables Native AOT publishing.
- Frontend lives under `LovelyGit/Frontend` and is a Vite + React 19 + TypeScript app; production frontend assets are copied into `LovelyGit/wwwroot` by the frontend build.
- `LovelyGit/Program.cs` starts InfiniFrame, serves `/` from `wwwroot/index.html`, enables native messaging, and coordinates database initialization.

## Where Code Lives
- `LovelyGit/Program.cs` also wires window settings, the startup update check, and cache cleanup.
- In `LovelyGit/Services/NativeMessaging`, `NativeMessaging` receives app messages and `Commands/CommandResolver` dispatches each request to its registered `CommandResponder<TArguments>`.
- `LovelyGit/Services/NativeMessaging/CommandResolvers/*` contains feature handlers and their JSON source-generation contexts.
- `LovelyGit/Services/Git` contains git parsing and commit graph construction; `LovelyFastGitParser` reads repository objects and `CommitGraph` builds paged graph responses.
- `LovelyGit/Services/Data` contains BLite persistence for known repositories, settings, and the transient commit graph cache.
- `LovelyGit/Frontend/src/main.tsx` calls `bootstrapApp.tsx` to initialize settings and appearance before rendering. `App.tsx` selects the new-tab, repository recovery, or graph workspace.
- `LovelyGit/Frontend/src/components` holds React UI by feature. `src/lib` holds native messaging, settings, repository context, and utilities. `src/generated` is codegen output.

## What The App Does
- LovelyGit is a desktop Git client with an ASP.NET Core backend and a React frontend hosted by InfiniFrame.
- The frontend sends typed requests through `src/lib/commands.ts`. `src/lib/nativeMessaging/client.ts` correlates responses by message type and ID and routes server notifications.
- A saved repository ID identifies a tab. `useRepositoryAvailability` checks the selected root before enabling the workspace. The backend pages commit graph data for the virtualized UI.
- Selecting a commit sends a commit-details command and displays changed-file/detail data in the sliding details panel.
- Settings are persisted in `LovelyGit.blite`. Keep the frontend settings model and defaults aligned with backend `SettingDefinition<T>` declarations.

## Commands
- Restore .NET local tools from `LovelyGit`: `dotnet tool restore`.
- Install frontend deps from `LovelyGit/Frontend`: `pnpm install --frozen-lockfile` (repo pins `pnpm@11.3.0`).
- Regenerate frontend C# contracts from `LovelyGit/Frontend`: `pnpm generate:csharp-types`.
- Run `pnpm prod` from `LovelyGit/Frontend` to generate contracts, type-check, and build the Vite assets into `../wwwroot`.
- Format/lint frontend from `LovelyGit/Frontend`: `pnpm lint` or `pnpm lint:fix` (both run Biome with writes).
- Build backend from repo root: `dotnet build LovelyGit/LovelyGit.csproj`.
- Publish like CI: build frontend first, then `dotnet publish LovelyGit/LovelyGit.csproj --configuration Release --framework net10.0 --runtime <rid> --self-contained true`.

## Codegen And Contracts
- Do not hand-edit `LovelyGit/Frontend/src/generated/**`; Biome intentionally excludes it.
- Mark exported C# contract types with `[TypeSharp]` and include serializable arguments and responses in the feature's `*JsonSerializerContext`.
- For each new request, add a `[NativeMessageContract]` entry to `NativeMessageType`, implement `CommandResponder<TArguments>`, register it in the feature's service collection extension, and rerun `pnpm generate:csharp-types`.
- When a responder handles multiple request names, update both its `CanRespondTo` method and `CommandResponderCatalog.NameOverrides`. Run `CommandResponderCatalogTests` through the backend gate so the desktop app can dispatch each name.
- The generation script runs TypeSharp, `scripts/generate-native-message-contracts.mjs` and the theme palette generator. Update `Frontend/src/lib/settings/Settings.ts` separately when adding settings in `Services/Settings`.

## Frontend Notes
- Use the `@/*` alias for `Frontend/src/*`; it is configured in Vite and TS configs.
- React Compiler is enabled through `@vitejs/plugin-react` plus `@rolldown/plugin-babel` in `vite.config.ts`; avoid unnecessary manual memoization unless measurements or existing patterns justify it.
- UI uses Tailwind v4 plus shadcn `base-nova` config in `components.json`; local VS Code settings suppress Tailwind canonical-class suggestions.

## File Size
- Keep every first-party authored source, test, script, stylesheet, configuration, and Markdown file at or below 250 physical lines. Split by responsibility before a file reaches the limit; do not compress formatting or combine statements merely to reduce the count.
- Run `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-FileLength.ps1` before committing. A feature is not complete while this gate fails for a first-party file it added or changed.
- Do not edit generated, vendored, or third-party-owned files solely to satisfy the limit. The gate explicitly exempts generated frontend contracts, built assets, and the existing shadcn component directory (`LovelyGit/Frontend/src/components/ui/`). New app-specific composition should live outside the shadcn directory when it would otherwise require modifying third-party-derived primitives.
- Intentionally centralized registries may be exempt when splitting them would destroy a useful single source of truth. `LovelyGit/Services/NativeMessaging/NativeMessageType.cs` is the canonical command registry and `LovelyGit/Frontend/src/lib/settings/theme/themeCatalog.ts` is the canonical theme catalog; both are explicitly exempt. Keep long registries grouped and easy to navigate.
- Keep exemptions narrow and path-based in `scripts/Test-FileLength.ps1`. Do not exempt an ordinary app directory or a first-party file because splitting it is inconvenient.

## Base UI And Lazy Overlay Safety
- LovelyGit's shadcn components use Base UI. Preserve Base UI's required component hierarchy when adding or adapting dialogs, dropdowns, context menus, popovers, tooltips, and other portals. In particular, `ContextMenu.GroupLabel`/`Menu.GroupLabel` must be nested inside the matching `ContextMenu.Group`/`Menu.Group`. Rendering a group label directly in a popup throws Base UI production error 31.
- This class of mistake can pass TypeScript and production builds because portal content is lazy-rendered. The failure appears only when the user opens the menu or overlay; in the desktop WebView it can leave the entire content area blank. A successful build is therefore not a sufficient test for a new or changed overlay.
- After adding or changing any lazy overlay, use CMG in the real LovelyGit WebView2 app to open every new trigger at least once (including right-click triggers), exercise its principal item, and run both page-error and error-console gates. For context menus attached to multiple surfaces, open each surface separately; for example, test both a sidebar branch row and a branch tag in the commit graph.
- If the app turns blank after an interaction, attach CMG before reproducing, then inspect `listPageErrors` and `listConsole --level error`. For a minified Base UI error, find the development message in the installed package with `rg "formatErrorMessage\\(<code>" LovelyGit/Frontend/node_modules/@base-ui/react`; fix the documented component hierarchy, rebuild the frontend, relaunch the native app, reproduce the interaction, and require clean diagnostics before reporting success.

## Design System
- Use semantic Tailwind/shadcn color tokens for app UI: `bg-background`, `bg-card`, `bg-popover`, `bg-sidebar`, `bg-muted`, `bg-secondary`, `bg-accent`, `text-foreground`, `text-muted-foreground`, `border-border`, `ring-ring`, and `bg-primary` for true primary emphasis. Avoid hard-coded colors in app chrome unless a preview/demo must intentionally show a fixed sample.
- Theme colors are CSS variables applied in `Frontend/src/lib/settings/theme/themeUtils.ts`. `background` is the user's base surface color; derived surfaces such as `card`, `popover`, `muted`, `secondary`, `accent`, `sidebar`, `border`, and `input` should stay related to that background so panels, dialogs, sidebars, lists, and hover states feel like the same theme.
- Do not use the user's accent color as a general surface color. In this app, `--accent` is a shadcn interaction surface used by hover, active, selected, dropdown, and menu rows. User accent choices should drive `primary`, `ring`, `sidebar-primary`, and other emphasis tokens, while `--accent` should remain a background-derived interaction surface.
- When adding new panels or dialogs, prefer `bg-popover` for floating/dialog surfaces, `bg-card` for framed sections and repeated items, `bg-background` for the main workspace, and `bg-sidebar` for side navigation. If a surface looks like it ignores a custom theme background, check whether it is using a hard-coded color, opacity over black/white, or the wrong semantic token.
- Theme and font settings must be applied before React renders in `Frontend/src/bootstrapApp.tsx` as well as live through the React hooks, so launch does not flash the wrong theme or font.
- After changing theme behavior, visually test at least one light and one dark custom background/accent combination in the real WebView2 app with CMG, and inspect screenshots for dialogs, sidebars, top nav, commit graph rows, details/working-changes panels, dropdowns, and hover/selected states.

### Motion And Animation

- Treat tasteful motion as part of LovelyGit's visual identity. Actively look for places where animation, micro-interactions, stagger, spring movement, or a polished entrance/exit can make a user-facing feature feel more beautiful, responsive, and crafted, even when the motion is primarily aesthetic. It should still feel intentional and restrained: reinforce the interface rather than distract from the work or compete with frequently repeated actions.
- Use the existing `motion` package through `motion/react` for coordinated enter/exit animation, shared layout movement, spring interactions, and sequences that must remain mounted long enough to animate out. Prefer the existing `AnimatePresence`, `LayoutGroup`, `layout`, `motion.*`, `whileHover`, and `whileTap` patterns over introducing another animation library or hand-rolled timers.
- Treat the repository tabs as the reference for spatial layout motion: `Tabs.tsx` and `RepositoryTab.tsx` use `LayoutGroup`, `AnimatePresence`, layout springs, and restrained hover/tap responses so tabs insert, close, resize, and reorder without visually jumping.
- Treat the details and diff surfaces as the reference for navigation motion: `SlidingDetailsPanel.tsx` animates the commit-details/working-changes panel in and out while preserving workspace context, while `App.tsx` uses `AnimatePresence` with short `x`, `opacity`, and `scale` transitions when a commit diff or working-tree diff slides over its parent view. New drill-in and back-out flows should preserve that same directional relationship.
- When designing a new user-facing surface, explicitly consider its motion treatment alongside its layout, color, and typography instead of adding animation only as an afterthought. Small hover/tap responses, softly staged content, animated selection indicators, and spatially consistent transitions are encouraged when they add delight or premium visual polish.
- Keep interactions immediate: never delay the underlying action to wait for an animation. Prefer short transitions and compositor-friendly `transform` and `opacity`; use layout animation only for small bounded UI such as tabs or side panels, never for every row in the commit graph or another large virtualized list. Honor reduced-motion preferences with Motion's reduced-motion facilities or Tailwind `motion-reduce` variants, and verify important transitions in the real WebView2 app with CMG.

## Allocation And Memory Efficiency
- Keep `PERFORMANCE.md` current in the same commit as every performance change. Record the affected workflow, before/after evidence, fixture, memory or process trade-offs, commit reference, and any rejected experiment worth preventing future agents from repeating.
- Prefer non-allocating implementations wherever they remain clear, safe, and measurably useful, and treat avoidable allocation as a performance bug in measured hot paths. Prefer `Span<T>`/`ReadOnlySpan<T>` for synchronous parsing and slicing, and `Memory<T>`/`ReadOnlyMemory<T>` when data must cross an asynchronous or heap-stored boundary, especially in the native Git parser, object/pack readers, diffing, serialization, and large collection transforms.
- Slice existing buffers instead of creating temporary strings or arrays. Prefer span-based parsing APIs, caller-provided buffers, streaming, pooling such as `ArrayPool<T>` for proven high-volume scratch storage, and bounded reusable caches where ownership and lifetime remain explicit.
- Do not introduce `Span<T>` or pooling mechanically. `Span<T>` is a stack-only `ref struct` and cannot safely cross `await`, iterator, capture, or long-lived object boundaries; use `ReadOnlyMemory<T>` or an owned buffer there. Do not trade clear ownership or correctness for microscopic savings in cold code.
- Back allocation-oriented changes with evidence proportional to the risk: focused benchmarks, allocation counters, representative parser/diff fixtures, or before/after runtime measurements. Preserve the simplest non-allocating API that materially improves throughput or memory use.

## Storybook And Component Accessibility
- Every new or edited React component must ship with an added or updated Storybook story, documentation and regression tests in the same commit. Update affected stories when a hook, shared style or provider changes the rendered behavior. Remove obsolete stories and reference pages when deleting a component.
- Follow [the component workshop guide](LovelyGit/Frontend/stories/README.md). Use typed metadata with `component`, describe the purpose, props, states and keyboard behavior, and use the real component. Exercise context-dependent children in a working parent, including the interaction that reveals lazy content. Generated source pages alone do not satisfy this requirement.
- Cover applicable normal, loading, empty, disabled, error, retry and cancellation states. Use deterministic fixtures in the isolated Storybook bridge. Never access real repositories, credentials or desktop commands from stories. Reuse assertions from `stories/checks.ts` and add colocated Vitest tests for behavior and failure paths.
- Write `play` tests that assert visible outcomes using accessible roles and names. Verify keyboard operation, focus order and restoration, status announcements, safe dismissal and disabled actions where relevant. Exercise portals in the owning document. Check narrow layouts, zoom, light and dark contrast, and reduced motion for affected surfaces.
- From `LovelyGit/Frontend`, run `pnpm storybook:reference` and review the generated diff. Run `pnpm storybook:check`, `pnpm storybook:types`, `pnpm test:stories` and `pnpm storybook:build` before committing. Install Chromium with `pnpm exec playwright install chromium --only-shell` or set `STORYBOOK_BROWSER_CHANNEL=chrome` for installed Chrome.
- Keep axe failures blocking. Investigate incomplete findings and verify accessibility in the real WebView2 app with CMG under the Visual Testing rules above. Run the frontend test gate too. Report the checks run, the observations from the affected stories and desktop workflows, and any unverified behavior or blockers. Never claim full accessibility from automated checks alone.

## Automated Testing
- Every new or changed behavior must include automated regression coverage in the same feature. Backend behavior belongs in `LovelyGit.Tests`; frontend logic and interactions belong in colocated Vitest `*.test.ts`/`*.test.tsx` files. A bug fix is incomplete until a test fails without the fix and passes with it.
- Happy-path-only coverage is not acceptable for a behavior that can reject input, fail, be cancelled, time out, partially complete, or perform a destructive action. Before considering a feature tested, enumerate its materially distinct outcomes and cover the successful path plus every relevant validation boundary, dependency/CLI failure, cancellation or timeout, destructive confirmation/cancellation, and no-mutation-on-failure invariant. If a category genuinely cannot occur, it does not need a synthetic test.
- Test the observable contract and safety outcome, not merely that a method or mock was called. Failure-path tests must assert the surfaced error and the resulting repository/UI state; destructive-command tests must prove cancellation leaves state unchanged; retryable operations must prove controls re-enable and a later retry can succeed. Prefer representative boundary cases over repetitive permutations that add no new confidence.
- Apply these standards when touching existing suites as well as new code. If an existing feature has only success coverage, add its missing high-risk non-happy paths before extending that feature; do not preserve weak tests as precedent.
- Never use the `C:\Projects\LovelyGit` working repository as a Git test fixture, even for a test that appears read-only or harmless; a failed assertion, malformed command, or future test change could damage active work. Create a fresh disposable repository under the test framework's temporary directory or `artifacts/`, give each test exclusive ownership, and constrain every mutating Git process and CMG journey to that repository. Apply the same rule to all repositories added by the user.
- Prefer fast deterministic unit tests for validators, parsers, state transitions, command construction, and presentation logic. Use temporary on-disk repositories for Git CLI/native-parser integration where real Git semantics are the behavior under test. Keep external networks, user credentials, clocks, and machine-global state out of the unit suite.
- Keep the complete backend gate below one minute on the development machine; the established baseline is roughly 30-36 seconds for 572 tests. Treat a sustained regression above one minute as a test-performance bug and profile it before adding more integration work.
- Before an expensive test or visual-test journey, run `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-LovelyGitSessionHealth.ps1`. Resolve reported leftover test trees or untracked LovelyGit instances before starting more work; never stack another suite on top of an unknown runner.
- Run the backend gate through `scripts/Invoke-LovelyGitTestGate.ps1` instead of invoking a long-running `dotnet test` directly. Its Windows Job Object terminates the complete owned process tree on timeout, cancellation, wrapper failure, or interrupted agent work. Adjust its explicit timeout when justified; do not bypass it because a previous run was slow.
- Validate changes to process ownership, test cleanup, or visual launching with `scripts/Test-ProcessSafety.ps1`. Safety tests must prove forged or stale ownership records cannot terminate unrelated processes.
- Do not launch `git.exe` merely to test validation, argument construction, cancellation before execution, simulated dependency failure, or LovelyGit-owned rollback logic. Validate before repository discovery where safe, inject the narrow command-runner boundary for simulated outcomes, and still assert the surfaced error plus concrete no-mutation state. Retain representative real-Git tests wherever Git's own semantics are the contract.
- Seed repeated Git scenarios from `RepositoryTemplate<TState>` and `InitializedRepositoryTemplate`, then give each test an exclusive disposable copy. Never share a mutable worktree between tests, and do not repeatedly run identical `git init`, identity configuration, or base-commit commands in every test.
- Keep reusable Git seeds inside `RepositoryTemplate<TState>` rather than a custom static temporary directory. The template lifetime groups seeds under one owned testhost root and the official gate reclaims it after exit; bypassing it leaks thousands of small Git objects into `%TEMP%` across repeated runs.
- Do not launch Git solely to assert state that the test can read authoritatively from HEAD, refs, or config after the production command has completed. Keep real Git for the mutation and for semantics only Git defines; use direct assertion-side reads to avoid process contention without weakening the observable outcome.
- For a performance contract that must not scale with unrelated refs, prefer `PackedRefFixture`: it keeps a representative loose-ref sample and stores the bulk in `packed-refs`, so Git still sees the complete ref set without thousands of fixture-only filesystem operations. Use thousands of loose files only when loose-ref enumeration itself is the behavior under test.
- Keep nested-shell integrations that suffer severe process contention in `GitShellIntegrationCollection`. Add a class only when isolated-versus-full timing proves substantial inflation; do not serialize ordinary Git/parser tests or use the collection to hide a slow implementation.
- Keep nested-shell classes sequential with each other, but do not globally disable unrelated test parallelism unless repeated isolated-versus-full evidence proves it necessary. Allocation and latency gates remain in the globally isolated `PerformanceTestCollection` because their counters are process-wide.
- Measure test timing from a clean runner state. Before trusting a comparison, ensure no orphaned `testhost` or prior test-gate process remains after a timeout or interrupted command, and confirm improvements with two complete `scripts/Invoke-LovelyGitTestGate.ps1` runs.
- Do not reduce runtime by deleting assertions, collapsing materially different outcomes, skipping tests, weakening repository-state checks, or replacing all real-Git coverage with mocks. Performance work must preserve or strengthen the observable safety contract.
- The official backend gate is `scripts/Invoke-LovelyGitTestGate.ps1`. Its normal path incrementally builds `LovelyGit.slnx`, then runs the compiled test assembly through VSTest to avoid repeating MSBuild test orchestration; coverage and filtered argument paths retain `dotnet test`. `LovelyGit.Tests/LovelyGit.Tests.csproj` must remain included in the solution and runnable without a private ad-hoc project.
- Collect backend coverage with `dotnet test LovelyGit.slnx --settings coverlet.runsettings --collect:"XPlat Code Coverage" --results-directory artifacts/coverage/backend`. Generated/compiler-generated code is excluded; do not exclude ordinary first-party code to improve the number.
- The official frontend gate is `pnpm test` from `LovelyGit/Frontend`; collect coverage with `pnpm test:coverage`. Use Testing Library with the jsdom environment for user-facing interactions and keep pure data/algorithm tests in the default Node environment.
- Keep component stories and generated source pages in sync with each TSX change. Run `pnpm storybook:reference` and review the diff. Verify with `pnpm storybook:check`, `pnpm storybook:types`, `pnpm test:stories`, and `pnpm storybook:build`. Follow [the component guide](LovelyGit/Frontend/stories/README.md) for the isolated browser setup.
- Do not hand-test a behavior in place of unit coverage when it can be automated. CMG real-app testing remains required for WebView2 integration, lazy overlays, motion, accessibility, and full user journeys, but it complements rather than replaces C# and frontend unit tests.
- Do not delete, weaken, skip, or broadly mock a failing test merely to make the suite green. First determine whether it exposes a production regression or a stale contract; fix production when the behavior is valid, and rewrite the test only when the desired current behavior is explicitly preserved by the replacement assertion.
- Coverage is a gap detector, not permission to write assertion-free tests. Cover success, validation, cancellation/error, and destructive-confirmation paths where they materially differ. Keep coverage reports under `artifacts/coverage/` and inspect uncovered first-party hot paths when planning the next tests.
- Coverage thresholds are a ratchet, not a target. Never lower or remove the configured frontend or backend coverage gates to accommodate new code; add meaningful tests and raise the thresholds as coverage improves. A passing global percentage does not excuse leaving newly changed behavior uncovered.

## Release/Runtime Gotchas
- See [release signing setup](docs/releasing/README.md) for the Windows and Apple secret names, provisioning steps, and screenshots. Keep this guide in sync with `.github/workflows/release.yml`.
- Release CI requires Node 24, .NET 10.x and 8.x, restored .NET tools, frozen pnpm install, frontend `pnpm run prod`, then runtime-specific `dotnet publish` and Velopack packaging.
- App data is stored in `%LOCALAPPDATA%/LovelyGit/LovelyGit.blite`; the cache DB `%LOCALAPPDATA%/LovelyGit/LovelyGit.Cache.blite` persists across launches and is rebuilt when `CacheSchemaVersion` changes.
