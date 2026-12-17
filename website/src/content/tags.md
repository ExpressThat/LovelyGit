# Tags and releases

Label a specific revision, inspect an older release and understand the difference between a local tag and one shared with a remote.

## Create a tag

Right-click the intended commit in the graph and choose **Create tag**. Check its short ID and subject first. Use a clear name such as `v1.2.0`.

![Choose a tag name and whether to include an annotation.](/screens/create-tag.png)

A lightweight tag points to a commit. Enable the message option for an annotated tag, which carries its own metadata. If you choose signing, ensure Git can access the signing key. Check the tag in **Refs** before pushing it to a remote.

## Open a tagged revision

![The tag menu offers detached checkout or a new branch from the tag.](/screens/tag-menu.png)

Choose **Create branch from** to work on a fix. For inspection alone, choose **Checkout detached**. An annotated tag has its own object ID. Check the resolved commit shown in the confirmation.

![A detached checkout preview names the tag and target commit.](/screens/tag.png)

If the tag moved during review, close the confirmation and reopen it for a fresh check. Create a branch before committing changes you want to keep.

## Remove or publish a tag

Copy the exact name if you need to compare it with a hosting service. Pushing a tag makes it available on that remote. It can also trigger release automation. Deleting a local tag leaves a published counterpart in place. Remote deletion affects others and requires the correct remote and permission.
