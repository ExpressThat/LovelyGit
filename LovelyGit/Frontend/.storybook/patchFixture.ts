import type { PatchPreviewResponse } from "@/generated/types";
import type { NativeRequestBodies } from "@/lib/nativeMessaging/types";

export const patchPreview: PatchPreviewResponse = {
	path: "Z:/Drafts/shortcuts.patch",
	fileName: "shortcuts.patch",
	files: [{ path: "docs/shortcuts.md", additions: 3, deletions: 1 }],
	reviewId: "a".repeat(64),
	selected: true,
	totalAdditions: 3,
	totalDeletions: 1,
	isTruncated: false,
};

export function patchRequest(command: string, body: unknown) {
	if (command === "ChoosePatchFile") {
		const { repositoryId } = body as NativeRequestBodies["ChoosePatchFile"];
		if (repositoryId === "cancel") return { selected: false };
		return patchPreview;
	}
	if (command !== "ApplyPatch") return;
	const args = body as NativeRequestBodies["ApplyPatch"];
	if (
		args.reviewId !== patchPreview.reviewId ||
		args.patchPath !== patchPreview.path
	)
		throw new Error("Missing patch review");
	if (args.repositoryId === "changed")
		throw new Error(
			"The patch or checkout changed. Choose the file again and review it before applying.",
		);
	if (args.repositoryId !== "staged" || !args.stageChanges || !args.reverse)
		throw new Error("Unexpected patch options");
	return {};
}
