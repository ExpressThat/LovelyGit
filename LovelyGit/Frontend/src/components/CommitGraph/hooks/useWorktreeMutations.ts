import { useRef, useState } from "react";
import type {
	KnownGitRepository,
	RepositoryWorktreeItem,
	WorktreeMutationAction,
} from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitMutationTimeoutMs } from "@/lib/gitMutationTimeout";
import { nativeDialogTimeoutMs } from "@/lib/nativeDialogTimeout";
import { useRepositoryContext } from "@/lib/repositoryContext";
import { toast } from "@/lib/toast";
import {
	reviewedHead,
	useWorktreeRemoval,
	type WorktreeOptions,
} from "./useWorktreeRemoval";

export function useWorktreeMutations({
	onRepositoryChanged,
	onWorktreeLockChanged,
	onWorktreeRemoved,
	repositoryId,
}: {
	onRepositoryChanged: () => void;
	onWorktreeLockChanged: (
		path: string,
		isLocked: boolean,
		lockReason: string,
	) => void;
	onWorktreeRemoved: (path: string) => void;
	repositoryId: string | null;
}) {
	const {
		repositories,
		reconcileRepository,
		reconcileRepositoryRemoval,
		setCurrentRepositoryId,
	} = useRepositoryContext();
	const [busyPath, setBusyPath] = useState<string | null>(null);
	const [createBranchName, setCreateBranchName] = useState<string | null>(null);
	const [lockTarget, setLockTarget] = useState<RepositoryWorktreeItem | null>(
		null,
	);
	const removal = useWorktreeRemoval(repositoryId, repositories);
	const running = useRef(false);

	const chooseDestination = () =>
		sendRequestWithResponse(
			{ commandType: "ChooseWorktreeDestination" },
			{ timeoutMs: nativeDialogTimeoutMs },
		);

	const create = async (worktreePath: string) => {
		if (!repositoryId || !createBranchName || busyPath) return;
		const branchName = createBranchName;
		setBusyPath(worktreePath);
		const toastId = toast.loading(`Creating worktree for ${branchName}`);
		try {
			await sendRequestWithResponse(
				{
					arguments: { branchName, repositoryId, worktreePath },
					commandType: "CreateWorktree",
				},
				{ timeoutMs: gitMutationTimeoutMs },
			);
			setCreateBranchName(null);
			onRepositoryChanged();
			toast.success(`Created worktree for ${branchName}`, { id: toastId });
		} catch (error) {
			toast.error(message(error, "Failed to create the worktree."), {
				id: toastId,
			});
		} finally {
			setBusyPath(null);
		}
	};

	const mutate = async (
		action: WorktreeMutationAction,
		worktree: RepositoryWorktreeItem,
		options: WorktreeOptions = {},
	) => {
		if (
			!repositoryId ||
			busyPath ||
			running.current ||
			isProtected(action, worktree)
		)
			return;
		running.current = true;
		setBusyPath(worktree.path);
		const toastId = toast.loading(loadingMessage(action, worktree));
		try {
			const request = async () => {
				const opened = await sendRequestWithResponse(
					{
						arguments: {
							action,
							expectedWorktreeId: action === "Remove" ? removal.savedId : null,
							expectedWorktreeHead:
								action === "Remove" ? reviewedHead(worktree) : null,
							force: options.force ?? false,
							lockReason: options.lockReason?.trim() || null,
							repositoryId,
							worktreePath: worktree.path,
						},
						commandType: "ManageWorktree",
					},
					{ timeoutMs: gitMutationTimeoutMs },
				);
				if (action === "Remove" && (opened?.id ?? null) !== removal.savedId)
					throw new Error(
						"The removal response did not match the reviewed tab. Refresh the worktree list.",
					);
				await afterSuccess(
					action,
					opened,
					reconcileRepository,
					reconcileRepositoryRemoval,
					setCurrentRepositoryId,
				);
			};
			if (action === "Remove") await removal.run(worktree, options, request);
			else await request();
			if (action === "Lock") setLockTarget(null);
			if (action === "Lock" || action === "Unlock") {
				onWorktreeLockChanged(
					worktree.path,
					action === "Lock",
					action === "Lock" ? options.lockReason?.trim() || "" : "",
				);
			}
			if (action === "Remove") {
				onWorktreeRemoved(worktree.path);
			}
			toast.success(successMessage(action, worktree), { id: toastId });
		} catch (error) {
			const details = message(error, "Worktree operation failed.");
			const failure =
				action === "Remove" && details.includes("Timed out")
					? "Git may still be removing the worktree. Check the folder and refresh the list before retrying."
					: details;
			if (action === "Remove" && removal.fail(failure)) toast.dismiss(toastId);
			else toast.error(failure, { id: toastId });
		} finally {
			running.current = false;
			setBusyPath(null);
		}
	};

	const manage = (
		action: WorktreeMutationAction,
		worktree: RepositoryWorktreeItem,
	) => {
		if (isProtected(action, worktree)) return;
		if (action === "Lock") setLockTarget(worktree);
		else if (action === "Remove") removal.select(worktree);
		else void mutate(action, worktree);
	};

	return {
		busyPath,
		chooseDestination,
		create,
		createBranchName,
		lockTarget,
		manage,
		mutate,
		removeTarget: removal.target,
		removalTabId: removal.savedId,
		removalError: removal.error,
		setCreateBranchName,
		setLockTarget,
		setRemoveTarget: removal.select,
	};
}

function isProtected(
	action: WorktreeMutationAction,
	worktree: RepositoryWorktreeItem,
) {
	return (
		(worktree.isMain || worktree.isCurrent) &&
		(action === "Remove" || action === "Lock" || action === "Unlock")
	);
}

async function afterSuccess(
	action: WorktreeMutationAction,
	opened: KnownGitRepository | null,
	reconcile: (repository: KnownGitRepository) => void,
	remove: (repositoryId: string) => void,
	select: (repositoryId: string | null) => Promise<void>,
) {
	if (action === "Remove" && opened) remove(opened.id);
	if (action === "Open" && opened) {
		reconcile(opened);
		await select(opened.id);
	}
}

function loadingMessage(
	action: WorktreeMutationAction,
	worktree: RepositoryWorktreeItem,
) {
	const verbs: Record<WorktreeMutationAction, string> = {
		Lock: "Locking",
		Open: "Opening",
		Remove: "Removing",
		Reveal: "Revealing",
		Terminal: "Opening terminal for",
		Unlock: "Unlocking",
	};
	return `${verbs[action]} ${worktree.branchName ?? "worktree"}`;
}

function successMessage(
	action: WorktreeMutationAction,
	worktree: RepositoryWorktreeItem,
) {
	const label = worktree.branchName ?? "detached worktree";
	const verbs: Record<WorktreeMutationAction, string> = {
		Lock: "Locked",
		Open: "Opened",
		Remove: "Removed",
		Reveal: "Revealed",
		Terminal: "Opened terminal for",
		Unlock: "Unlocked",
	};
	return `${verbs[action]} ${label}`;
}

function message(error: unknown, fallback: string) {
	return error instanceof Error ? error.message : fallback;
}

export type WorktreeMutationController = ReturnType<
	typeof useWorktreeMutations
>;
