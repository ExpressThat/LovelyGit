# Find a regression

Use Git bisect to locate the commit that introduced a reproducible problem by testing a series of intermediate revisions.

## Set a repeatable test

Choose a check with a clear outcome, such as whether a specific document opens. Confirm it fails on the current revision and succeeds on an earlier one. Use the same input and environment at each step. Commit or stash any local work first.

![Start bisect from a commit that you know passed the test.](/screens/commit-menu.png)

## Find a regression with bisect

Start on a revision where you can reproduce the bug. Right-click an earlier working commit in the graph and choose **Start bisect**. Git uses that commit as good and the current HEAD as bad. Save local edits before starting because Git may switch revisions.

Test the revision shown in the bisect panel. Choose **Good** if it works, **Bad** if it reproduces the bug or **Skip** if you cannot test it. When Git identifies the first bad commit, **Reset** ends the session and returns you to the starting checkout.

If a merge, rebase, cherry-pick or revert is paused, finish or abort it before changing bisect. If another tool changes the session or your drive disconnects, reconnect the original checkout, reload the session and check which revision is selected. If Git already ran, inspect the result before repeating the action.

![The bisect panel shows the candidate revision and the Good, Bad, Skip and Reset controls.](/screens/bisect.png)

## Interpret the result

**Good** moves the known working boundary forward. **Bad** narrows the failing side. **Skip** leaves the answer unknown for that revision. If several adjacent revisions cannot be tested, Git may report more than one possible culprit.

Record the identified commit ID before using **Reset**. Inspect that commit and its parent in the graph. Bisect identifies the boundary for your test. Fixing or reverting it is a separate decision.
