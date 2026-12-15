import type {
	WorkingTreeChangedFile,
	WorkingTreeChangesPageResponse,
	WorkingTreeChangesResponse,
} from "@/generated/types";

export type WorkingTreePageGroup = "Working" | "Staged";

export const WORKING_TREE_PAGE_SIZE = 250;
export const MAX_EAGER_WORKING_TREE_CHANGES = 1_000;

export interface WorkingTreePagingState {
	isLoading: boolean;
	loadPage: (group: WorkingTreePageGroup, offset: number) => Promise<void>;
	snapshotId: string;
	stagedCount: number;
	stagedOffset: number;
	totalCount: number;
	unmergedCount: number;
	workingCount: number;
	workingOffset: number;
}

export function createPagedWorkingTreeChanges(
	working: WorkingTreeChangesPageResponse,
	staged: WorkingTreeChangesPageResponse | null,
): WorkingTreeChangesResponse {
	const changes = mergeWorkingTreePage(
		emptyPagedChanges(totalCount(working)),
		working,
	);
	return staged ? mergeWorkingTreePage(changes, staged) : changes;
}

export function mergeWorkingTreePage(
	current: WorkingTreeChangesResponse,
	page: WorkingTreeChangesPageResponse,
) {
	if (page.group === "Staged") {
		return { ...current, staged: page.files };
	}

	return {
		...current,
		unmerged: groupFiles(page.files, "Unmerged"),
		unstaged: groupFiles(page.files, "Unstaged"),
		untracked: groupFiles(page.files, "Untracked"),
	};
}

export function totalCount(page: WorkingTreeChangesPageResponse) {
	return page.stagedCount + page.workingCount;
}

function emptyPagedChanges(count: number): WorkingTreeChangesResponse {
	return {
		isComplete: false,
		staged: [],
		totalCount: count,
		unmerged: [],
		unstaged: [],
		untracked: [],
	};
}

function groupFiles(
	files: WorkingTreeChangedFile[],
	group: WorkingTreeChangedFile["group"],
) {
	return files.filter((file) => file.group === group);
}
