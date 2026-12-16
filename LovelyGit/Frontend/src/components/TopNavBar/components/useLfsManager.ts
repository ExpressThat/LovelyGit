import { useCallback, useLayoutEffect, useMemo, useRef, useState } from "react";
import type { GitLfsAction, LfsRepositoryState } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitMutationTimeoutMs } from "@/lib/gitMutationTimeout";
import { toast } from "@/lib/toast";

export function useLfsManager(repositoryId: string | null) {
	const [state, setState] = useState<LfsRepositoryState | null>(null);
	const [isLoading, setIsLoading] = useState(false);
	const [busyAction, setBusyAction] = useState<GitLfsAction | null>(null);
	const [busyPattern, setBusyPattern] = useState<string | null>(null);
	const [error, setError] = useState<string | null>(null);

	const [failure, setFailure] = useState<string | null>(null);
	const visit = useMemo(() => ({ repositoryId }), [repositoryId]);
	const active = useRef<typeof visit | null>(null);
	const pending = useRef(false);
	const needsRefresh = useRef(false);

	useLayoutEffect(() => {
		active.current = visit;
		pending.current = false;
		needsRefresh.current = false;
		setState(null);
		setIsLoading(false);
		setBusyAction(null);
		setBusyPattern(null);
		setFailure(null);
		setError(null);
		return () => {
			active.current = null;
		};
	}, [visit]);

	const load = useCallback(async () => {
		if (!visit.repositoryId || active.current !== visit || pending.current)
			return;
		pending.current = true;
		needsRefresh.current = true;
		setIsLoading(true);
		setState(null);
		setFailure(null);
		setError(null);
		try {
			const response = await sendRequestWithResponse({
				commandType: "GetGitLfsState",
				arguments: { repositoryId: visit.repositoryId },
			});
			if (active.current !== visit) return;
			needsRefresh.current = !response.isAvailable;
			setState(response);
		} catch (loadError) {
			if (active.current !== visit) return;
			setError(message(loadError, "Could not read Git LFS state"));
		} finally {
			if (active.current === visit) {
				pending.current = false;
				setIsLoading(false);
			}
		}
	}, [visit]);

	async function run(action: GitLfsAction, pattern: string | null = null) {
		if (
			!repositoryId ||
			active.current !== visit ||
			pending.current ||
			needsRefresh.current
		)
			return false;
		pending.current = true;
		setFailure(null);
		setBusyAction(action);
		setBusyPattern(pattern);
		try {
			const nextState = await sendRequestWithResponse(
				{
					commandType: "ManageGitLfs",
					arguments: { action, pattern, repositoryId },
				},
				{ timeoutMs: gitMutationTimeoutMs },
			);
			if (active.current !== visit) return false;
			needsRefresh.current = !nextState.isAvailable;
			setState(nextState);
			setError(null);
			toast.success(successMessage(action));
			return true;
		} catch (runError) {
			if (active.current !== visit) return false;
			const detail = message(
				runError,
				"Git LFS could not complete the operation",
			);
			const timeout = /timed out/i.test(detail);
			if (
				timeout ||
				/may have changed|refresh before retrying|different checkout|saved folder|saved list|saved path/i.test(
					detail,
				)
			) {
				needsRefresh.current = true;
				setState(null);
				setError(
					timeout
						? "Git LFS may still be running. Refresh and check the result before trying again."
						: detail,
				);
				return false;
			}
			setFailure(detail);
			if (action !== "Prune") toast.error(detail, { duration: 8_000 });
			return false;
		} finally {
			if (active.current === visit) {
				pending.current = false;
				setBusyAction(null);
				setBusyPattern(null);
			}
		}
	}

	return {
		busyAction,
		busyPattern,
		error,
		failure,
		clearFailure: () => setFailure(null),
		isLoading,
		load,
		run,
		state,
	};
}

function successMessage(action: GitLfsAction) {
	if (action === "Install") return "Git LFS initialized for this repository";
	if (action === "Track") return "LFS pattern tracked";
	if (action === "Untrack") return "LFS pattern removed";
	if (action === "Fetch") return "LFS objects fetched";
	if (action === "Pull") return "LFS objects updated";
	return "Unused LFS objects pruned";
}

function message(error: unknown, fallback: string) {
	return error instanceof Error && error.message ? error.message : fallback;
}
