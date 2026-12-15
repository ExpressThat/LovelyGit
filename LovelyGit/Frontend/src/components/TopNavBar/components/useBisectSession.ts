import { useCallback, useLayoutEffect, useRef, useState } from "react";
import type { GitBisectAction, GitBisectState } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { subscribeToRepositoryEvent } from "@/lib/repositoryEvents";
import { type ToastId, toast } from "@/lib/toast";
import {
	getCachedBisectState,
	invalidateBisectState,
	setCachedBisectState,
} from "./bisectStateCache";

export const CACHED_BISECT_REFRESH_DELAY_MS = 500;

export function useBisectSession(
	repositoryId: string | null,
	onRepositoryChanged?: () => void,
) {
	const [state, setState] = useState<GitBisectState | null>(null);
	const [isLoading, setIsLoading] = useState(false);
	const [error, setError] = useState<string | null>(null);
	const active = useRef<string | null>(null);
	const pending = useRef<ToastId | null>(null);
	const reviewed = useRef<string | null>(null);
	const [busyAction, setBusyAction] = useState<GitBisectAction | null>(null);
	const requestId = useRef(0);
	const refreshTimerRef = useRef<number | null>(null);

	const load = useCallback(async () => {
		if (active.current !== repositoryId || pending.current !== null) return;
		reviewed.current = null;
		if (refreshTimerRef.current != null) {
			window.clearTimeout(refreshTimerRef.current);
			refreshTimerRef.current = null;
		}
		if (!repositoryId) {
			setState(null);
			return;
		}
		const currentRequest = ++requestId.current;
		setError(null);
		setIsLoading(true);
		try {
			const response = await sendRequestWithResponse({
				commandType: "GetBisectState",
				arguments: { repositoryId },
			});
			if (currentRequest === requestId.current) {
				if (!response || (response.isActive && !response.stateId))
					throw new Error("Could not verify the bisect session.");
				reviewed.current = response.stateId;
				setCachedBisectState(repositoryId, response);
				setState(response);
			}
		} catch (error) {
			if (currentRequest === requestId.current) {
				invalidateBisectState(repositoryId);
				setState(null);
				const detail = message(error, "Could not read the bisect session");
				setError(detail);
				toast.error(detail);
			}
		} finally {
			if (currentRequest === requestId.current) setIsLoading(false);
		}
	}, [repositoryId]);

	useLayoutEffect(() => {
		active.current = repositoryId;
		requestId.current++;
		const cached = repositoryId ? getCachedBisectState(repositoryId) : null;
		reviewed.current = cached?.stateId ?? null;
		setBusyAction(null);
		setError(null);
		setState(cached);
		setIsLoading(false);
		if (repositoryId && !cached) {
			refreshTimerRef.current = window.setTimeout(
				() => void load(),
				CACHED_BISECT_REFRESH_DELAY_MS,
			);
		}
		const unsubscribe = subscribeToRepositoryEvent(
			repositoryId,
			"CommitGraphChanged",
			() => void load(),
		);
		return () => {
			requestId.current++;
			active.current = null;
			reviewed.current = null;
			if (pending.current !== null) toast.dismiss(pending.current);
			pending.current = null;
			if (refreshTimerRef.current != null) {
				window.clearTimeout(refreshTimerRef.current);
				refreshTimerRef.current = null;
			}
			unsubscribe();
		};
	}, [load, repositoryId]);

	async function run(action: GitBisectAction) {
		if (
			!repositoryId ||
			active.current !== repositoryId ||
			pending.current !== null ||
			!state?.isActive ||
			!state.stateId ||
			reviewed.current !== state.stateId ||
			action === "Start" ||
			(action !== "Reset" && (state.revisionError || state.firstBadCommit))
		)
			return;
		const request = ++requestId.current;
		invalidateBisectState(repositoryId);
		setError(null);
		setBusyAction(action);
		const toastId = toast.loading(`${actionLabel(action)}…`);
		pending.current = toastId;
		try {
			const response = await sendRequestWithResponse(
				{
					commandType: "ManageBisect",
					arguments: {
						action,
						goodCommit: null,
						repositoryId,
						expectedStateId: state.stateId,
					},
				},
				{ timeoutMs: 30_000 },
			);
			if (request !== requestId.current) return;
			if (!response || (response.isActive && !response.stateId)) {
				reviewed.current = null;
				setState(null);
				throw new Error("Could not verify the bisect session.");
			}
			reviewed.current = response.stateId;
			setCachedBisectState(repositoryId, response);
			setState(response);
			toast.success(successLabel(action, response), { id: toastId });
			try {
				await onRepositoryChanged?.();
			} catch (refreshError) {
				if (request === requestId.current)
					setError(
						message(
							refreshError,
							"The session changed, but the repository could not refresh.",
						),
					);
			}
		} catch (error) {
			if (request !== requestId.current) return;
			let detail = message(error, "Git could not update the bisect session");
			if (detail.startsWith("Timed out waiting for 'ManageBisect'")) {
				detail =
					"Git may still be running. Check the repository and reload the session before trying again.";
				reviewed.current = null;
				setState(null);
			}
			setError(detail);
			toast.error(detail, { id: toastId });
		} finally {
			if (request === requestId.current) {
				pending.current = null;
				setBusyAction(null);
			}
		}
	}

	return { busyAction, error, isLoading, load, run, state };
}

function actionLabel(action: GitBisectAction) {
	if (action === "MarkGood") return "Marking this revision good";
	if (action === "MarkBad") return "Marking this revision bad";
	if (action === "Skip") return "Skipping this revision";
	return "Resetting bisect";
}

function successLabel(action: GitBisectAction, state: GitBisectState) {
	if (action === "Reset") return "Bisect session reset";
	if (state.firstBadCommit) return "First bad commit found";
	return `${actionLabel(action)} complete`;
}

function message(error: unknown, fallback: string) {
	return error instanceof Error && error.message ? error.message : fallback;
}
