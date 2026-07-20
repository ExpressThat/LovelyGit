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
) {
	if (!onPreliminary) return loadWorkingTreeChangesMode(repositoryId, false);
	let preliminary: ReturnTypeResult;
	try {
		preliminary = await loadWorkingTreeChangesMode(repositoryId, true);
	} catch {
		return loadWorkingTreeChangesMode(repositoryId, false);
	}
	if (preliminary.isComplete) return preliminary;
	onPreliminary(preliminary);
	return loadWorkingTreeChangesMode(repositoryId, false);
}

async function loadWorkingTreeChangesMode(
	repositoryId: string,
	trackedOnly: boolean,
) {
	const requestKey = `${repositoryId}:${trackedOnly}`;
	const existing = pendingChanges.get(requestKey);
	if (existing) return existing;
	const pending = sendRequestWithResponse(
		{
			commandType: "GetWorkingTreeChanges",
			arguments: { allowIncompleteSummary: false, repositoryId, trackedOnly },
		},
		{ timeoutMs: workingTreeStatusTimeoutMs },
	).then((changes) => changes ?? createEmptyWorkingTreeChanges());
	pendingChanges.set(requestKey, pending);
	try {
		return await pending;
	} finally {
		if (pendingChanges.get(requestKey) === pending) {
			pendingChanges.delete(requestKey);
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
