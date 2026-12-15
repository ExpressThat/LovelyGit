import { flushSync } from "react-dom";
import type {
	WorkingTreeChangedFile,
	WorkingTreeChangesResponse,
} from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitMutationTimeoutMs } from "@/lib/gitMutationTimeout";
import { toast } from "@/lib/toast";
import { applyOptimisticIndexMutation } from "./OptimisticWorkingTreeIndex";
import { uniquePaths } from "./WorkingChangesPanelParts";
import { waitForWorkingTreePaint } from "./WorkingTreePaintBoundary";

export type IndexCommandType =
	| "StageWorkingTreeFiles"
	| "UnstageWorkingTreeFiles";

export async function runIndexCommand({
	changes,
	commandType,
	files,
	includeAll,
	onRefresh,
	repositoryId,
	setActionError,
	setIsMutating,
	setOptimisticChanges,
	setSelectedKeys,
}: {
	changes: WorkingTreeChangesResponse | null;
	commandType: IndexCommandType;
	files: WorkingTreeChangedFile[];
	includeAll: boolean;
	onRefresh: () => Promise<void> | void;
	repositoryId: string;
	setActionError: (message: string | null) => void;
	setIsMutating: (isMutating: boolean) => void;
	setOptimisticChanges: (changes: WorkingTreeChangesResponse | null) => void;
	setSelectedKeys: (keys: Set<string>) => void;
}) {
	if (!changes || (!includeAll && files.length === 0)) {
		return;
	}
	const paths = includeAll ? [] : uniquePaths(files);

	flushSync(() => {
		setIsMutating(true);
		setActionError(null);
		setOptimisticChanges(
			applyOptimisticIndexMutation(
				changes,
				commandType === "StageWorkingTreeFiles" ? "stage" : "unstage",
				files,
				includeAll,
			),
		);
	});
	await waitForWorkingTreePaint();
	let indexUpdated = false;
	try {
		await sendRequestWithResponse({
			commandType,
			arguments: {
				includeAll,
				paths,
				repositoryId,
			},
		});
		indexUpdated = true;
		setSelectedKeys(new Set());
		await onRefresh();
		setOptimisticChanges(null);
		toast.success(indexSuccessMessage(commandType, includeAll, paths.length), {
			id: "working-tree-index",
		});
	} catch (error) {
		if (!indexUpdated) {
			setOptimisticChanges(null);
		}
		setActionError(
			error instanceof Error
				? error.message
				: indexUpdated
					? "The index was updated, but its status could not be refreshed."
					: "Failed to update the index.",
		);
	} finally {
		setIsMutating(false);
	}
}

function indexSuccessMessage(
	commandType: IndexCommandType,
	includeAll: boolean,
	fileCount: number,
) {
	const action =
		commandType === "StageWorkingTreeFiles" ? "Staged" : "Unstaged";
	if (includeAll) return `${action} all changes`;
	return `${action} ${fileCount.toLocaleString()} ${fileCount === 1 ? "file" : "files"}`;
}

export async function commitStagedChanges({
	amend,
	expectedHeadHash,
	expectedHeadReference,
	changes,
	commitBody,
	commitTitle,
	onCommitSuccess,
	repositoryId,
	sign,
	setActionError,
	onCommitted,
	setIsCommitting,
}: {
	amend: boolean;
	expectedHeadHash: string | null;
	expectedHeadReference: string | null;
	changes: WorkingTreeChangesResponse | null;
	commitBody: string;
	commitTitle: string;
	onCommitSuccess: () => Promise<void> | void;
	repositoryId: string;
	sign: boolean;
	setActionError: (message: string | null) => void;
	onCommitted: () => void;
	setIsCommitting: (busy: boolean) => void;
}) {
	if (
		!changes ||
		(!amend && changes.staged.length === 0) ||
		commitTitle.trim().length === 0
	) {
		return;
	}

	if (amend && (!expectedHeadHash || !expectedHeadReference)) {
		setActionError("Load a valid commit preview before amending.");
		return;
	}
	let committed = false;
	setIsCommitting(true);
	setActionError(null);
	try {
		await sendRequestWithResponse(
			{
				commandType: "CommitStagedChanges",
				arguments: {
					amend,
					expectedHeadHash,
					expectedHeadReference,
					body: commitBody,
					repositoryId,
					sign,
					title: commitTitle,
				},
			},
			{ timeoutMs: gitMutationTimeoutMs },
		);
		committed = true;
		onCommitted();
		await onCommitSuccess();
	} catch (error) {
		const reason = error instanceof Error ? error.message : "";
		if (
			!committed &&
			reason.startsWith("Timed out waiting for 'CommitStagedChanges'")
		) {
			setActionError(
				"Git may still be committing. Check the commit history before retrying.",
			);
			return;
		}
		setActionError(
			committed
				? `Changes committed, but refresh failed. ${reason}`.trim()
				: reason || "Failed to commit staged changes.",
		);
	} finally {
		setIsCommitting(false);
	}
}

export async function loadHeadCommitMessage(repositoryId: string) {
	return sendRequestWithResponse({
		commandType: "GetHeadCommitMessage",
		arguments: { repositoryId },
	});
}
