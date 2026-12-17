# Search commits

Find a commit by message, contributor, email address or hash. Narrow the results to a branch, tag or period of time.

## Start a search

Use **Search commits** in the toolbar or **Ctrl+F**. Enter a distinctive subject fragment such as `sky`, a contributor’s email or a commit ID. A longer hash prefix is useful when several commits match.

![Advanced filters and matches for sky in the Atlas repository.](/screens/filter.png)

## Combine filters

Open **Advanced commit filters** beside the search box. **Author** accepts a name or email. **Branch or tag** restricts the history you search. **From** and **Until** bound the commit date. Use the date format shown by your system.

For example, start with a word from a change, add the author, then narrow the time window. Clear the filters one at a time to understand which constraint removed a result.

## Inspect a result

Read the subject, author, short hash and date. Use **↑** and **↓** to choose a result and **Enter** to open it. Confirm the full hash in Commit Details before taking action. Press **Escape** to exit the search.

## Missing results

Search follows reachable history. Check the selected repository, ref and date range. If the result indicates a partial scan, use **Search deeper** to continue. A shallow clone may lack older objects. Fetch the necessary history before searching again. For a previous local branch position, inspect the [reflog](/docs/reset).
