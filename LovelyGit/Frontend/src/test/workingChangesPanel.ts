import type {
	WorkingTreeChangedFile,
	WorkingTreeChangesResponse,
} from "@/generated/types";

export function response(): WorkingTreeChangesResponse {
	return {
		isComplete: true,
		staged: [],
		totalCount: 1,
		unmerged: [],
		unstaged: [file()],
		untracked: [],
	};
}

export function emptyResponse(): WorkingTreeChangesResponse {
	return {
		isComplete: true,
		staged: [],
		totalCount: 0,
		unmerged: [],
		unstaged: [],
		untracked: [],
	};
}

export function file(group: WorkingTreeChangedFile["group"] = "Unstaged") {
	return {
		additions: 1,
		deletions: 0,
		group,
		isBinary: false,
		oldPath: null,
		path: "file.ts",
		status: "Modified",
	};
}
