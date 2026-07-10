import type { CommitGraphRow } from "@/generated/types";
import { CommitOperationDialog } from "./CommitOperationDialog";

export function CherryPickDialog({
	commit,
	currentBranchName,
	onOpenChange,
	onOpenWorkingChanges,
	onRepositoryChanged,
	repositoryId,
}: {
	commit: CommitGraphRow | null;
	currentBranchName: string | null;
	onOpenChange: (commit: CommitGraphRow | null) => void;
	onOpenWorkingChanges: () => void;
	onRepositoryChanged: () => void;
	repositoryId: string | null;
}) {
	return (
		<CommitOperationDialog
			commit={commit}
			currentBranchName={currentBranchName}
			mode="cherry-pick"
			onOpenChange={onOpenChange}
			onOpenWorkingChanges={onOpenWorkingChanges}
			onRepositoryChanged={onRepositoryChanged}
			repositoryId={repositoryId}
		/>
	);
}
