import {
	loadWorkingTreeChangeSummary,
	loadWorkingTreeChanges,
} from "./WorkingTreeChangesRequests";
import {
	getCachedWorkingTreeSummary,
	setCachedWorkingTreeSummary,
} from "./workingTreeSummaryCache";

type Changes = NonNullable<Awaited<ReturnType<typeof loadWorkingTreeChanges>>>;

export async function loadWorkingTreeChangesForDisplay(
	repositoryId: string,
	loadPaged: (repositoryId: string) => Promise<Changes>,
	onPreliminary: (changes: Changes) => void,
) {
	let summary = getCachedWorkingTreeSummary(repositoryId);
	if (!summary) {
		summary = await loadWorkingTreeChangeSummary(repositoryId, true);
		setCachedWorkingTreeSummary(repositoryId, summary);
	}

	if (!summary.shouldPreloadChanges) {
		return { changes: await loadPaged(repositoryId), isPaged: true };
	}

	return {
		changes: await loadWorkingTreeChanges(repositoryId, onPreliminary),
		isPaged: false,
	};
}
