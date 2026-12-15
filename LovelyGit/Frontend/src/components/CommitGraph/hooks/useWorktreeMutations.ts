import type {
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

import { useWorktreeSession } from "./useWorktreeSession";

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
	const session = useWorktreeSession(repositoryId);
	const { createBranchName, lockTarget } = session;
	const removal = useWorktreeRemoval(repositoryId, repositories);

	const chooseDestination = () =>
		sendRequestWithResponse(
			{ commandType: "ChooseWorktreeDestination" },
			{ timeoutMs: nativeDialogTimeoutMs },
		);

	const create = async (worktreePath: string) => {
		if (!repositoryId || !createBranchName || !worktreePath.trim()) return;
		const branchName = createBranchName;
		const toastId = session.begin(
			worktreePath,
			`Creating worktree for ${branchName}`,
		);
		if (toastId === null) return;
		try {
			await sendRequestWithResponse(
				{
					arguments: { branchName, repositoryId, worktreePath },
					commandType: "CreateWorktree",
				},
				{ timeoutMs: gitMutationTimeoutMs },
			);
			if (!session.current()) return;
			session.closeCreate();
			onRepositoryChanged();
			toast.success(`Created worktree for ${branchName}`, { id: toastId });
		} catch (error) {
			const failure = message(error, "Failed to create the worktree.");
			if (!session.current()) {
				toast.error(failure, { description: worktreePath });
				return;
			}
			toast.dismiss(toastId);
			session.setDialogError(failure);
		} finally {
			session.finish();
		}
	};

	const mutate = async (
		action: WorktreeMutationAction,
		worktree: RepositoryWorktreeItem,
		options: WorktreeOptions = {},
	) => {
		if (!repositoryId || isProtected(action, worktree)) return;
		const toastId = session.begin(
			worktree.path,
			loadingMessage(action, worktree),
		);
		if (toastId === null) return;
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
				// The saved list is global. Selection and row changes belong to this visit.
				if (action === "Remove" && opened)
					reconcileRepositoryRemoval(opened.id);
				if (action === "Open" && opened) {
					reconcileRepository(opened);
					if (session.current()) await setCurrentRepositoryId(opened.id);
				}
			};
			if (action === "Remove") await removal.run(worktree, options, request);
			else await request();
			if (!session.current()) return;
			if (action === "Open") session.closeCreate();
			if (action === "Lock") session.closeLock();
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
			const failure = message(error, "Worktree operation failed.");
			if (!session.current()) {
				toast.error(failure, { description: worktree.path });
			} else if (action === "Remove" && removal.fail(failure)) {
				toast.dismiss(toastId);
			} else if (
				(action === "Lock" && lockTarget) ||
				(action === "Open" && createBranchName !== null)
			) {
				toast.dismiss(toastId);
				session.setDialogError(failure);
			} else toast.error(failure, { id: toastId });
		} finally {
			session.finish();
		}
	};

	const manage = (
		action: WorktreeMutationAction,
		worktree: RepositoryWorktreeItem,
	) => {
		if (!session.ready() || isProtected(action, worktree)) return;
		if (action === "Lock") session.setLockTarget(worktree);
		else if (action === "Remove") removal.select(worktree);
		else void mutate(action, worktree);
	};

	return {
		busyPath: session.busyPath,
		dialogError: session.dialogError,
		chooseDestination,
		create,
		createBranchName,
		lockTarget,
		manage,
		mutate,
		removeTarget: removal.target,
		removalTabId: removal.savedId,
		removalError: removal.error,
		setCreateBranchName: session.setCreateBranchName,
		setLockTarget: session.setLockTarget,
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
	if (!(error instanceof Error)) return fallback;
	if (error.message.includes("Timed out"))
		return "Git may still be working. Check the folder and refresh the worktree list before retrying.";
	return error.message;
}

export type WorktreeMutationController = ReturnType<
	typeof useWorktreeMutations
>;
