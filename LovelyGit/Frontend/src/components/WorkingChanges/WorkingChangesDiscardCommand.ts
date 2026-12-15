import { flushSync } from "react-dom";
import type {
	WorkingTreeChangedFile,
	WorkingTreeChangesResponse,
} from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitMutationTimeoutMs } from "@/lib/gitMutationTimeout";
import { applyOptimisticDiscard } from "./OptimisticWorkingTreeDiscard";
import { waitForWorkingTreePaint } from "./WorkingTreePaintBoundary";

export async function discardWorkingChanges({
	changes,
	discardFiles,
	expectedReview,
	isCurrentRepository,
	onRefresh,
	repositoryId,
	setActionError,
	setDiscardFiles,
	setIsMutating,
	setOptimisticChanges,
	setSelectedKeys,
}: DiscardWorkingChangesOptions) {
	if (
		!changes ||
		discardFiles.length === 0 ||
		!expectedReview ||
		!isCurrentRepository()
	)
		return;

	flushSync(() => {
		setIsMutating(true);
		setActionError(null);
		setOptimisticChanges(applyOptimisticDiscard(changes, discardFiles));
		setDiscardFiles([]);
		setSelectedKeys(new Set());
	});
	let discardCompleted = false;
	try {
		await waitForWorkingTreePaint();
		if (!isCurrentRepository()) return;
		await sendRequestWithResponse(
			{
				commandType: "DiscardWorkingTreeChanges",
				arguments: { files: discardFiles, repositoryId, expectedReview },
			},
			{ timeoutMs: gitMutationTimeoutMs },
		);
		discardCompleted = true;
		if (!isCurrentRepository()) return;
		await onRefresh();
		if (isCurrentRepository()) setOptimisticChanges(null);
	} catch (error) {
		if (!isCurrentRepository()) return;
		if (!discardCompleted) setOptimisticChanges(null);
		if (
			!discardCompleted &&
			error instanceof Error &&
			error.message.startsWith(
				"Timed out waiting for 'DiscardWorkingTreeChanges'",
			)
		) {
			setActionError(
				"Discard may still be running. Check the working tree before trying again.",
			);
			return;
		}
		setActionError(
			error instanceof Error
				? error.message
				: discardCompleted
					? "Changes were discarded, but status could not be refreshed."
					: "Failed to discard selected changes.",
		);
	} finally {
		setIsMutating(false);
	}
}

type DiscardWorkingChangesOptions = {
	changes: WorkingTreeChangesResponse | null;
	discardFiles: WorkingTreeChangedFile[];
	expectedReview: string;
	isCurrentRepository: () => boolean;
	onRefresh: () => Promise<void> | void;
	repositoryId: string;
	setActionError: (message: string | null) => void;
	setDiscardFiles: (files: WorkingTreeChangedFile[]) => void;
	setIsMutating: (isMutating: boolean) => void;
	setOptimisticChanges: (changes: WorkingTreeChangesResponse | null) => void;
	setSelectedKeys: (keys: Set<string>) => void;
};
