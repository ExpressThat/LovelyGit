# File history and blame

Find which revision changed a file and who last touched a particular line. Start from the commit whose version you want to investigate.

## Open file actions

Select the commit in the graph. In Commit Details, right-click a file to choose **View file history** or **View line blame**. A normal click instead opens its [diff](/docs/diffs).

![History and blame are available from the file row in Commit Details.](/screens/file-menu.png)

## Follow the file through time

![File history for a newly added file, with one matching revision.](/screens/file-history.png)

Filter by message, author or hash. Use the arrow keys to choose a revision and Enter to inspect it. The count reflects the commits examined. The path and starting revision matter, so check both before concluding that a change never happened.

## Trace an individual line

![Line blame aligns author information and commit IDs with source lines.](/screens/blame.png)

Find the relevant line number and follow its attribution to open the responsible commit. Read the full diff and message to understand why the change happened. Reformatting or moving a block can change attribution even when the behaviour stays the same.

## When there is no source view

Binary files cannot provide meaningful text-line attribution. If a file was deleted, inspect the parent that still contained it. If history is incomplete, check that the underlying objects are present and retry after restoring the missing history.
