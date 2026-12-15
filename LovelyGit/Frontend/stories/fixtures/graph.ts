import type { CommitGraphResponse, CommitGraphRow } from "@/generated/types";
import { commit } from "./commit";

export const branch = "feature/harbor-navigation-and-keyboard-shortcuts";
export const mergeRow: CommitGraphRow = {
	commit: {
		author: commit.author,
		date: commit.date,
		email: commit.email,
		hash: commit.hash,
		message: commit.subject,
		stats: null,
		signatureKind: "None",
		refs: [
			{ name: branch, kind: "Local", remoteUrl: null },
			{ name: "release-1", kind: "Tag", remoteUrl: null },
			{ name: "release-2", kind: "Tag", remoteUrl: null },
		],
	},
	activeLanesAbove: [],
	activeLanesBelow: [],
	colorIndex: 0,
	edgesAbove: [],
	edgesBelow: [],
	isBranchTip: true,
	isMergeCommit: true,
	lane: 0,
	laneColorsAbove: [],
	laneColorsBelow: [],
	rowIndex: 0,
};

export function graphResponse(): CommitGraphResponse {
	return {
		currentBranchName: branch,
		unavailableCommitHash: null,
		laneCount: 2,
		hasMore: false,
		nextCursor: null,
		remotePrefixes: [],
		remoteRepositoryUrl: null,
		rows: [mergeRow],
		totalRows: 1,
	};
}
