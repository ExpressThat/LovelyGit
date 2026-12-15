# Partial staging follow-up

Windows WebView2, 15 December 2026. Commit **Refresh working diffs after partial staging and restore keyboard focus**. The preceding backend change was `bc3c831f`.

## Reproduction

Use the visual-test helper with an isolated `LOVELYGIT_DATA_DIRECTORY` and a new temporary checkout. Attach CMG before interacting with the app. Keep the existing Git repositories on the machine out of the journey.

1. Create a two-line untracked file. Stage its first line from the diff. Check the Git index contains only that line. The right panel should list the path once per group. The count describes changes, so these two rows contribute two changes.
2. Without closing the diff, stage the remaining line. Check the completion heading and the focus on **Back to working changes**. Return, open the staged addition and unstage its whole hunk. Git should report the original file as untracked.
3. In a tracked file insert one line at the start and another between two unchanged lines. Stage only the later insertion. Check the exact position in the index. Edit the first line on disk while its comparison is open. The stale action should leave the index alone and focus **Retry**. Retrying should reload the edited line without staging it.
4. Edit lines 800 and 810 of a 1,000-line text file. In the full side-by-side view scroll near line 800. Stage that line, switch to the combined view and stage the remaining replacement. Inspect both the cached diff and working file after each step.

## Results and limits

- CMG confirmed all four workflows at 1440×1000. The compressed full-file diff retained a 14,100 px scroll offset after staging line 800. Git showed the first replacement in the index and the second only in the working file. The reduced-motion check used CMG media emulation.
- At 1100×760 the two-line hunk in `桟橋-notes.txt` staged successfully. At 800×600 unstaging both lines returned the file to untracked status. The completion screen retained the Unicode filename, hid the obsolete group and toolbar, and focused **Back to working changes** at both sizes.
- The accessibility snapshots included the named diff region, selection status, error alert and Retry button. CMG reported no page errors or error-level console entries. The screenshots and snapshots are local artifacts under `artifacts/wf-*`.
- Chrome Storybook checks cover Enter, error recovery, disabled actions, completion and a 360 px container at 125% zoom. The isolated bridge makes no Git calls. The accessibility scan runs after interaction assertions.
- CMG moved focus with Tab. Its Enter simulation delivered keydown and keyup with key code 0 and no native activation on the return button. The same happened on an existing panel button. Enter activation passed in Storybook. A physical keyboard and a screen reader remain unverified in the desktop host.
