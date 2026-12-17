# Appearance and settings

Adjust light and dark palettes, choose fonts, change diff defaults and control how LovelyGit handles signing and remote operations.

## Set your theme

Select the gear on the right of the toolbar, then **Appearance**. **System** follows your operating system. **Light** and **Dark** select one mode regardless of the system setting.

![Appearance shows both previews and the controls for the light palette.](/screens/appearance.png)

Configure the light and dark themes independently. Choose a preset to begin. **Accent** highlights primary actions and focus. **Background** sets the base surface and **Foreground** controls normal text. Check the preview for readable text on additions and deletions as well as on neutral panels.

**UI font** affects the interface. **Code font** is used for source text. Scroll to reach the second theme panel. Choose a preset again if custom colours make text difficult to read.

## File Diff View

![Default layout, context, wrapping and whitespace controls.](/screens/diff-settings.png)

Choose **Side by side** for parallel columns or **Combined** for one stream. **Changes** limits the view to edited regions. **Full file** includes unchanged sections. Adjust **Context Lines** with the minus and plus controls. Use **Line Wrapping** for long lines. **Ignore whitespace-only changes** can conceal meaningful indentation. Review the complete [diff](/docs/diffs) before staging.

## Graph View

![The Refs Panel setting controls the left sidebar.](/screens/graph-settings.png)

Hide **Refs Panel** for wider messages or show it for quick branch, tag and stash navigation. This changes visibility only. The underlying references stay in Git.

## Git and Remote Operations

**Git → Commit Signing** sets the default for new and amended commits. It requires a working [signing configuration](/docs/identity).

![Default Fetch/Pull Action in Remote Operations.](/screens/sync-settings.png)

The selected action runs when you press the main down-arrow button. **Fetch** updates your view of remote history. Pull variants may integrate changes into your current branch. Review [the differences](/docs/sync) before choosing a default.
