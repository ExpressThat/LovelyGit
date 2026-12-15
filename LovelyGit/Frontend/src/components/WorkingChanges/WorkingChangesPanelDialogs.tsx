import type { WorkingTreeChangedFile } from "@/generated/types";
import { DiscardWorkingTreeChangesDialog } from "./DiscardWorkingTreeChangesDialog";
import { UndoLastCommitDialog } from "./UndoLastCommitDialog";
import type { DiscardReview } from "./useDiscardReview";
import type { useUndoLastCommit } from "./useUndoLastCommit";

export function WorkingChangesPanelDialogs({
	discardReview,
	isMutating,
	onDiscardFilesChange,
	onDiscardWorkingChanges,
	undo,
}: {
	discardReview: DiscardReview | null;
	isMutating: boolean;
	onDiscardFilesChange: (files: WorkingTreeChangedFile[]) => void;
	onDiscardWorkingChanges: () => void;
	undo: ReturnType<typeof useUndoLastCommit>;
}) {
	return (
		<>
			<UndoLastCommitDialog
				error={undo.error}
				isLoading={undo.isLoading}
				isOpen={undo.isOpen}
				isUndoing={undo.isUndoing}
				onClose={undo.close}
				onConfirm={() => void undo.confirm()}
				preview={undo.preview}
			/>
			<DiscardWorkingTreeChangesDialog
				files={discardReview?.files ?? []}
				isReviewing={
					!!discardReview && !discardReview.review && !discardReview.error
				}
				reviewError={discardReview?.error}
				isDiscarding={isMutating}
				isOpen={!!discardReview}
				onConfirm={onDiscardWorkingChanges}
				onOpenChange={(isOpen) => {
					if (!isOpen && !isMutating) onDiscardFilesChange([]);
				}}
			/>
		</>
	);
}
