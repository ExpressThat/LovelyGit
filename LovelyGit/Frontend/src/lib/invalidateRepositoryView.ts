import { invalidateCommitGraphSession } from "@/components/CommitGraph/hooks/commitGraphSession";
import { invalidateRemoteSyncStatus } from "@/components/TopNavBar/components/remoteSyncStatusCache";
import { invalidateCachedWorkingTreeChanges } from "@/components/WorkingChanges/workingTreeChangesCache";
import { invalidateWorkingTreeSummary } from "@/components/WorkingChanges/workingTreeSummaryCache";
import { invalidateRepositoryRefs } from "@/lib/repositoryRefsCache";
import { invalidateCommitDetails } from "./commitDetailsCache";
import { invalidateCommitFileDiffs } from "./commitFileDiffCache";

// A tab ID can outlive the checkout at its saved path. Drop all snapshots
// before the next mount so the sidebar and graph agree on the first read.
export function invalidateRepositoryView(repositoryId: string) {
	invalidateCommitDetails(repositoryId);
	invalidateCommitFileDiffs(repositoryId);
	invalidateCommitGraphSession(repositoryId);
	invalidateCachedWorkingTreeChanges(repositoryId);
	invalidateWorkingTreeSummary(repositoryId);
	invalidateRepositoryRefs(repositoryId);
	invalidateRemoteSyncStatus(repositoryId, "disconnected");
}
