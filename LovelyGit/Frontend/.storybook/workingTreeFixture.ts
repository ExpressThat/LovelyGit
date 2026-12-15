import type { WorkingTreeChangesPageResponse } from "@/generated/types";
import type { NativeRequestBodies } from "@/lib/nativeMessaging/types";

const workingCount = 1001;
let expireNextPage = false;

export function discardFiles(body: unknown, repositoryId: string) {
	const args = body as NativeRequestBodies["DiscardWorkingTreeChanges"];
	if (
		args.expectedReview !== "fixture-review" ||
		args.repositoryId !== repositoryId
	)
		throw new Error("Review the files again.");
	return {};
}

export function expirePage() {
	expireNextPage = true;
	return () => {
		expireNextPage = false;
	};
}

export function workingTreeRequest(
	command: "GetWorkingTreeChangeSummary" | "GetWorkingTreeChangesPage",
	body: unknown,
) {
	if (command === "GetWorkingTreeChangeSummary")
		return {
			hasChanges: true,
			isComplete: true,
			shouldPreloadChanges: false,
			totalCount: workingCount,
		};
	const { group, offset, limit, snapshotId } =
		body as NativeRequestBodies["GetWorkingTreeChangesPage"];
	if (group !== "Working" || (snapshotId && snapshotId !== "today"))
		throw new Error("Unexpected working-tree request");
	const expired = offset > 0 && expireNextPage;
	if (expired) expireNextPage = false;
	return {
		snapshotId: expired ? "yesterday" : "today",
		group,
		offset,
		stagedCount: 0,
		workingCount,
		unmergedCount: 0,
		files: Array.from(
			{ length: Math.min(limit, workingCount - offset) },
			(_, index) => ({
				group: "Untracked",
				status: "Untracked",
				oldPath: null,
				additions: 0,
				deletions: 0,
				isBinary: false,
				path: `note-${String(offset + index + 1).padStart(4, "0")}.txt`,
			}),
		),
	} satisfies WorkingTreeChangesPageResponse;
}
