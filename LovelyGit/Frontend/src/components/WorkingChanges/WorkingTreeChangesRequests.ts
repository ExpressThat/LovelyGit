import { sendRequestWithResponse } from "@/lib/commands";
import { createEmptyWorkingTreeChanges } from "./OptimisticWorkingTreeChanges";
import type { WorkingTreePageGroup } from "./WorkingTreePaging";

const workingTreeStatusTimeoutMs = 60_000;
const pendingChanges = new Map<string, Promise<ReturnTypeResult>>();

export function loadWorkingTreeChangesPage(
	repositoryId: string,
	group: WorkingTreePageGroup,
	offset: number,
	snapshotId: string | null,
) {
	return sendRequestWithResponse(
		{
			commandType: "GetWorkingTreeChangesPage",
			arguments: {
				group,
				limit: 250,
				offset,
				repositoryId,
				snapshotId,
			},
		},
		{ timeoutMs: workingTreeStatusTimeoutMs },
	);
}

export async function loadWorkingTreeChanges(
	repositoryId: string,
	onPreliminary?: (changes: ReturnTypeResult) => void,
	isCurrent?: () => boolean,
) {
	if (!onPreliminary)
		return loadWorkingTreeChangesMode(repositoryId, false, isCurrent);
	let preliminary: ReturnTypeResult;
	try {
		preliminary = await loadWorkingTreeChangesMode(
			repositoryId,
			true,
			isCurrent,
		);
	} catch {
		return loadWorkingTreeChangesMode(repositoryId, false, isCurrent);
	}
	if (isCurrent && !isCurrent()) return preliminary;
	if (preliminary.isComplete) return preliminary;
	onPreliminary(preliminary);
	return loadWorkingTreeChangesMode(repositoryId, false, isCurrent);
}

async function loadWorkingTreeChangesMode(
	repositoryId: string,
	trackedOnly: boolean,
	isCurrent?: () => boolean,
) {
	if (isCurrent && !isCurrent())
		throw new Error("Working-tree request superseded.");
	// The panel coalesces its own reads. A later visit must never join an abandoned scan.
	const shared = isCurrent ? null : pendingChanges;
	const requestKey = `${repositoryId}:${trackedOnly}`;
	const existing = shared?.get(requestKey);
	if (existing) return existing;
	const pending = sendRequestWithResponse(
		{
			commandType: "GetWorkingTreeChanges",
			arguments: { allowIncompleteSummary: false, repositoryId, trackedOnly },
		},
		{ timeoutMs: workingTreeStatusTimeoutMs },
	).then((changes) => changes ?? createEmptyWorkingTreeChanges());
	shared?.set(requestKey, pending);
	try {
		return await pending;
	} finally {
		if (shared?.get(requestKey) === pending) {
			shared.delete(requestKey);
		}
	}
}

export async function loadWorkingTreeChangeSummary(
	repositoryId: string,
	allowIncompleteSummary = false,
) {
	const summary = await sendRequestWithResponse(
		{
			commandType: "GetWorkingTreeChangeSummary",
			arguments: { allowIncompleteSummary, repositoryId, trackedOnly: false },
		},
		{ timeoutMs: workingTreeStatusTimeoutMs },
	);
	return (
		summary ?? {
			hasChanges: false,
			isComplete: true,
			shouldPreloadChanges: true,
			totalCount: 0,
		}
	);
}

type ReturnTypeResult = ReturnType<typeof createEmptyWorkingTreeChanges>;
