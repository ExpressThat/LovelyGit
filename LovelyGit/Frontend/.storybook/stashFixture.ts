import type { NativeRequestBodies } from "@/lib/nativeMessaging/types";
import { invalidateRepositoryRefs } from "@/lib/repositoryRefsCache";
import { commit, repositoryRefs } from "../stories/fixtures/commit";

export const savedWork = {
	commitHash: commit.hash,
	createdAtUnixSeconds: 1700000000,
	message: "Preserve keyboard navigation",
	selector: "stash@{0}",
};
export const recentWork = {
	...savedWork,
	commitHash: "e".repeat(40),
	message: "Update toolbar spacing",
};
type State =
	| "offline"
	| "review"
	| "moved"
	| "deleted"
	| "locked"
	| "retry"
	| "restored";
const trials = new Map<string, State>();

export function startStashTrial(id: string, state: State) {
	invalidateRepositoryRefs(id);
	trials.set(id, state);
	return () => {
		trials.delete(id);
		invalidateRepositoryRefs(id);
	};
}

export function stashRefs(body: unknown) {
	const { knownRepositoryId: id } =
		body as NativeRequestBodies["GetRepositoryRefs"];
	const state = trials.get(id);
	if (!state) return repositoryRefs;
	if (state === "offline") {
		trials.set(id, "review");
		throw new Error("The checkout is offline.");
	}
	const stashes =
		state === "moved"
			? [recentWork, { ...savedWork, selector: "stash@{1}" }]
			: state === "deleted"
				? []
				: [savedWork];
	return { ...repositoryRefs, stashes };
}

export function manageStash(body: unknown) {
	const {
		repositoryId: id,
		action,
		expectedCommitHash,
		selector,
	} = body as NativeRequestBodies["ManageStash"];
	const state = trials.get(id);
	if (
		state === "restored" &&
		(action === "Pop" || action === "Branch") &&
		selector === savedWork.selector &&
		expectedCommitHash === savedWork.commitHash
	) {
		trials.set(id, "moved");
		return {
			appliedWarning:
				"The stash was already applied. Git could not lock refs/stash.",
			selectionChanged: false,
			stashes: null,
		};
	}
	if (
		!state ||
		action !== "Drop" ||
		selector !== savedWork.selector ||
		expectedCommitHash !== savedWork.commitHash
	)
		throw new Error("Unexpected stash request.");
	if (state === "review") {
		trials.set(id, "moved");
		return { selectionChanged: true, stashes: null };
	}
	if (state === "locked") {
		trials.set(id, "retry");
		throw new Error("Git is busy.");
	}
	trials.set(id, "deleted");
	return { selectionChanged: false, stashes: [] };
}

export function inspectionDetails(body: unknown) {
	const { repositoryId, commitHash } =
		body as NativeRequestBodies["GetCommitDetails"];
	if (repositoryId !== "inspect-stash" && repositoryId !== "inspect-untracked")
		return commit;
	const parent = "b".repeat(40);
	if (commitHash === parent) {
		const populated = repositoryId === "inspect-untracked";
		return {
			...commit,
			hash: parent,
			parents: [],
			changedFiles: populated
				? [
						{
							...commit.changedFiles[0],
							path: "untracked.md",
							status: "Added",
							additions: 1,
							deletions: 0,
						},
					]
				: [],
			stats: { additions: populated ? 1 : 0, deletions: 0 },
		};
	}
	return { ...commit, parents: [...commit.parents, parent] };
}
