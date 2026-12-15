import { useLayoutEffect, useRef, useState } from "react";
import { type RepositoryStashItem, StashAction } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitMutationTimeoutMs } from "@/lib/gitMutationTimeout";
import { invalidateRepositoryRefs } from "@/lib/repositoryRefsCache";
import { type ToastId, toast } from "@/lib/toast";
import { useStashEntries } from "./useStashEntries";
import { useStashRecovery } from "./useStashRecovery";
import { waitForWorkingTreePaint } from "./WorkingTreePaintBoundary";

export function useStashDialog(
	repositoryId: string,
	onRepositoryChanged: () => Promise<void> | void,
	controlled?: {
		onOpenChange: (open: boolean) => void;
		open: boolean;
	},
	createSelectedOnly = false,
	createPaths: string[] = [],
	onCreateSuccess?: (
		selectedOnly: boolean,
		paths: string[],
		includeUntracked: boolean,
	) => void,
) {
	const [busyAction, setBusyAction] = useState<StashAction | null>(null);

	const [branchTarget, setBranchTarget] = useState<RepositoryStashItem | null>(
		null,
	);
	const [dropTarget, setDropTarget] = useState<RepositoryStashItem | null>(
		null,
	);
	const [includeUntracked, setIncludeUntracked] = useState(true);

	const [message, setMessage] = useState("");
	const [internalOpen, setInternalOpen] = useState(false);
	const open = controlled?.open ?? internalOpen;
	const setOpen = controlled?.onOpenChange ?? setInternalOpen;
	const [restoreIndex, setRestoreIndex] = useState(true);

	const { branchNames, isLoading, loadError, loadStashes, replace, stashes } =
		useStashEntries(repositoryId, open);
	const recovery = useStashRecovery(repositoryId, open, loadError);
	const [notice, setNotice] = useState<string | null>(null);
	const pending = useRef<ToastId | null>(null);
	const active = useRef<string | null>(repositoryId);
	useLayoutEffect(() => {
		active.current = repositoryId;
		setDropTarget(null);
		setBranchTarget(null);
		setMessage("");
		setNotice(null);
		setBusyAction(null);
		return () => {
			active.current = null;
			if (pending.current !== null) toast.dismiss(pending.current);
			pending.current = null;
		};
	}, [repositoryId]);

	const reload = async () => {
		if (pending.current !== null || active.current !== repositoryId) return;
		setNotice(null);
		await loadStashes(true);
	};

	const runAction = async (
		action: StashAction,
		stash?: RepositoryStashItem,
		branchName?: string,
	) => {
		if (
			pending.current !== null ||
			active.current !== repositoryId ||
			loadError ||
			recovery.alreadyApplied(action, stash?.commitHash) ||
			(action !== StashAction.Create && (!stash || isLoading))
		)
			return;
		const stashCountBefore = stashes.length;
		setNotice(null);
		setBusyAction(action);
		const actionLabel = stashActionLabel(action);
		const toastId = toast.loading(`${actionLabel} in progress`);
		pending.current = toastId;
		const current = () =>
			active.current === repositoryId && pending.current === toastId;
		try {
			await waitForWorkingTreePaint();
			if (!current()) return;
			const response = await sendRequestWithResponse(
				{
					arguments: {
						action,
						branchName:
							action === StashAction.Branch ? (branchName ?? null) : null,
						includeUntracked,
						message:
							action === StashAction.Create ? message.trim() || null : null,
						paths: action === StashAction.Create ? createPaths : [],
						repositoryId,
						restoreIndex,
						selectedOnly: action === StashAction.Create && createSelectedOnly,
						selector: stash?.selector ?? null,
						expectedCommitHash: stash?.commitHash ?? null,
					},
					commandType: "ManageStash",
				},
				{ timeoutMs: gitMutationTimeoutMs },
			);
			invalidateRepositoryRefs(repositoryId);
			if (!current()) return;
			if (response?.appliedWarning && stash) {
				setBranchTarget(null);
				setDropTarget(null);
				recovery.remember({
					hash: stash.commitHash,
					branch: branchName,
					warning: response.appliedWarning,
				});
				replace([], response.appliedWarning);
				toast.error("Work restored. Review the stash before removing it.", {
					id: toastId,
				});
				reconcileWithoutBlocking(onRepositoryChanged);
				return;
			}
			if (response?.selectionChanged) {
				setDropTarget(null);
				setBranchTarget(null);
				const warning =
					"The stash list changed. No action was taken. Review the latest entries and select the stash again.";
				setNotice(warning);
				toast.error(warning, { id: toastId });
				await loadStashes(true);
				return;
			}
			if (action === StashAction.Create) setMessage("");
			if (action === StashAction.Branch) setBranchTarget(null);
			setDropTarget(null);
			if (response?.stashes) {
				replace(response.stashes);
			} else if (action === StashAction.Create) {
				const refreshed = await loadStashes(true);
				if (current() && refreshed && refreshed.length <= stashCountBefore) {
					await waitForWorkingTreePaint();
					if (current()) await loadStashes(true);
				}
			} else if (action !== StashAction.Apply) {
				await loadStashes(true);
			}
			if (!current()) return;
			toast.success(`${actionLabel} complete`, { id: toastId });
			try {
				if (action === StashAction.Create)
					onCreateSuccess?.(createSelectedOnly, createPaths, includeUntracked);
				if (action === StashAction.Create || action === StashAction.Branch)
					reconcileWithoutBlocking(onRepositoryChanged);
				else await onRepositoryChanged();
			} catch {
				if (current())
					setNotice(
						"The stash action completed, but the workspace could not refresh.",
					);
			}
		} catch (error) {
			if (!current()) return;
			if (
				error instanceof Error &&
				error.message.startsWith("Timed out waiting for 'ManageStash'")
			) {
				const warning =
					"Git may still be running. Check the repository and reload the stash list before trying again.";
				invalidateRepositoryRefs(repositoryId);
				replace([], warning);
				setBranchTarget(null);
				setDropTarget(null);
				toast.error(warning, { id: toastId });
				return;
			}
			toast.error(
				error instanceof Error ? error.message : `${actionLabel} failed.`,
				{ id: toastId },
			);
		} finally {
			if (current()) {
				pending.current = null;
				setBusyAction(null);
			}
		}
	};

	return {
		applied: recovery.applied,
		recovery: recovery.recovery,
		reloadRef: recovery.reloadRef,
		branchNames,
		branchTarget,
		busyAction,
		dropTarget,
		includeUntracked,
		isLoading,
		loadError,
		message,
		notice,
		reload,
		open,
		restoreIndex,
		runAction,
		setDropTarget,
		setBranchTarget,
		setIncludeUntracked,
		setMessage,
		setOpen,
		setRestoreIndex,
		stashes,
	};
}

function reconcileWithoutBlocking(callback: () => Promise<void> | void) {
	try {
		void Promise.resolve(callback()).catch(() => undefined);
	} catch {
		// The stash already succeeded; the normal working-tree error surface owns refresh failures.
	}
}

function stashActionLabel(action: StashAction) {
	return action === StashAction.Create
		? "Stash changes"
		: action === StashAction.Apply
			? "Apply stash"
			: action === StashAction.Pop
				? "Pop stash"
				: action === StashAction.Branch
					? "Create branch from stash"
					: "Delete stash";
}
