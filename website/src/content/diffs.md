# Read a diff

Compare files line by line, switch between layouts and check exactly which text a staging action includes.

## Before and after

![A side-by-side diff with replacements in the background colour and star radius function.](/screens/diff.png)

In **Working Changes**, an unstaged diff compares the working file with the index. A staged diff compares the index with the current commit. The same path can have both comparisons. In **Commit Details**, the diff describes an already committed change.

The old and new line numbers belong to their respective versions. A minus sign marks removed text and a plus marks inserted text. A replacement contains both. Use the action in the Stage column to move a change into the index.

## Layout and context

- **Side by side** aligns the old and new versions horizontally. **Combined** puts deletions and insertions in one stream.
- **Changes** shows edited hunks with surrounding lines. A hunk is a group of nearby edits. **Full file** includes the unchanged regions too.
- **Context** changes the number of unchanged lines around an edit. Increase it if you cannot see the containing function.
- **Wrap lines** fits long text into the viewport. Visual wraps leave the actual source lines intact.
- **Ignore whitespace** filters whitespace differences from the comparison. Turn it off to review indentation, tabs or end-of-line changes.

![The added file in Commit Details shows an empty before column.](/screens/file.png)

## Changed while reviewing

If another editor writes to the file, refresh the comparison before selecting lines. When the comparison no longer matches the index, LovelyGit may reject the action. Recheck staged and unstaged groups before repeating it. For binary and non-UTF-8 content, stage the entire file.

Choose [File Diff View settings](/docs/appearance#file-diff-view) for defaults that apply beyond the current comparison.
