import type { CommitGraphResponse, CommitGraphRow } from "@/generated/types";

export function graphPage(
	start: number,
	count: number,
	hasMore: boolean,
): CommitGraphResponse {
	return {
		currentBranchName: "main",
		unavailableCommitHash: null,
		hasMore,
		laneCount: 1,
		nextCursor: hasMore ? String(start + count) : null,
		remotePrefixes: ["origin"],
		remoteRepositoryUrl: "https://example.test/repo",
		rows: Array.from({ length: count }, (_, offset) => row(start + offset)),
		totalRows: hasMore ? start + count * 2 : start + count,
	};
}

function row(rowIndex: number): CommitGraphRow {
	return {
		activeLanesAbove: [],
		activeLanesBelow: [],
		colorIndex: 0,
		commit: {
			author: "Author",
			date: rowIndex,
			email: "author@example.invalid",
			hash: rowIndex.toString(16).padStart(40, "0"),
			message: `Commit ${rowIndex}`,
			refs: [],
			signatureKind: "None",
			stats: null,
		},
		edgesAbove: [],
		edgesBelow: [],
		isBranchTip: false,
		isMergeCommit: false,
		lane: 0,
		laneColorsAbove: [],
		laneColorsBelow: [],
		rowIndex,
	};
}
