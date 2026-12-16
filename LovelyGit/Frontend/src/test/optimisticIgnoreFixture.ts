import type {
	WorkingTreeChangedFile,
	WorkingTreeChangesResponse,
} from "@/generated/types";

export function response(
	untracked: WorkingTreeChangedFile[],
): WorkingTreeChangesResponse {
	return {
		isComplete: true,
		staged: [],
		totalCount: untracked.length,
		unmerged: [],
		unstaged: [],
		untracked,
	};
}

export function file(
	path: string,
	group: WorkingTreeChangedFile["group"] = "Untracked",
): WorkingTreeChangedFile {
	return {
		additions: 0,
		deletions: 0,
		group,
		isBinary: false,
		oldPath: null,
		path,
		status: "Added",
	};
}
