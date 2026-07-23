import type { WorkingTreeChangedFile } from "@/generated/types";
import { DiscardWorkingTreeChangesDialog } from "./DiscardWorkingTreeChangesDialog";
import { UndoLastCommitDialog } from "./UndoLastCommitDialog";
import type { useUndoLastCommit } from "./useUndoLastCommit";

export function WorkingChangesPanelDialogs({
	discardFiles,
	isMutating,
	onDiscardFilesChange,
	onDiscardWorkingChanges,
	undo,
}: {
	discardFiles: WorkingTreeChangedFile[];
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
				files={discardFiles}
				isDiscarding={isMutating}
				isOpen={discardFiles.length > 0}
				onConfirm={onDiscardWorkingChanges}
				onOpenChange={(isOpen) => {
					if (!isOpen && !isMutating) onDiscardFilesChange([]);
				}}
			/>
		</>
	);
}
