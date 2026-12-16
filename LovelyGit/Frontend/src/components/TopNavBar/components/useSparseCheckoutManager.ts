import { useCallback, useLayoutEffect, useMemo, useRef, useState } from "react";
import {
	decodeGzipBase64,
	encodeGzipBase64,
} from "@/components/CommitFileDiff/compactPayloadCompression";
import type {
	SparseCheckoutAction,
	SparseCheckoutState,
} from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitMutationTimeoutMs } from "@/lib/gitMutationTimeout";
import { toast } from "@/lib/toast";

export function useSparseCheckoutManager(repositoryId: string) {
	const [state, setState] = useState<SparseCheckoutState | null>(null);
	const [isLoading, setIsLoading] = useState(false);
	const [busyAction, setBusyAction] = useState<SparseCheckoutAction | null>(
		null,
	);
	const [error, setError] = useState<string | null>(null);

	const [failure, setFailure] = useState<string | null>(null);
	const visit = useMemo(() => ({ repositoryId }), [repositoryId]);
	const active = useRef<{
		visit: typeof visit;
		pending: boolean;
		needsReload: boolean;
	} | null>(null);
	useLayoutEffect(() => {
		active.current = { visit, pending: false, needsReload: false };
		setError(null);
		setFailure(null);
		setBusyAction(null);
		setState(null);
		setIsLoading(false);
		return () => {
			active.current = null;
		};
	}, [visit]);

	const load = useCallback(async () => {
		const session = active.current;
		if (session?.visit !== visit || session.pending) return;
		session.pending = true;
		session.needsReload = true;
		setIsLoading(true);
		setError(null);
		setState(null);
		setFailure(null);
		try {
			const reply = await sendRequestWithResponse({
				commandType: "GetSparseCheckoutState",
				arguments: { repositoryId: visit.repositoryId },
			});
			if (active.current !== session) return;
			const decoded = await decodeState(reply);
			if (active.current !== session) return;
			session.needsReload = false;
			setState(decoded);
		} catch (loadError) {
			if (active.current === session)
				setError(message(loadError, "Could not read sparse-checkout state"));
		} finally {
			if (active.current === session) {
				session.pending = false;
				setIsLoading(false);
			}
		}
	}, [visit]);

	async function run(
		action: SparseCheckoutAction,
		coneMode: boolean,
		patternText: string,
	) {
		const session = active.current;
		if (session?.visit !== visit || session.pending || session.needsReload)
			return false;
		session.pending = true;
		let completed = false;
		setFailure(null);
		setBusyAction(action);
		try {
			const compactPatternText =
				action === "Set" && patternText.length >= 64_000
					? await encodeGzipBase64(patternText)
					: "";
			if (active.current !== session) return false;
			const reply = await sendRequestWithResponse(
				{
					commandType: "ManageSparseCheckout",
					arguments: {
						action,
						coneMode,
						patternText: compactPatternText ? "" : patternText,
						patternTextGzipBase64: compactPatternText,
						repositoryId,
					},
				},
				{ timeoutMs: gitMutationTimeoutMs },
			);
			if (active.current !== session) return false;
			completed = true;
			const nextState = await decodeState(reply);
			if (active.current !== session) return false;
			setState(nextState);
			setError(null);
			toast.success(
				action === "Disable"
					? "Full working tree restored"
					: "Sparse checkout updated",
			);
			return true;
		} catch (runError) {
			if (active.current !== session) return false;
			const reason = message(runError, "Sparse checkout could not be updated");
			const timedOut = /timed out|timeout/i.test(reason);
			if (
				completed ||
				timedOut ||
				/refresh before retrying|may have changed|different checkout|checkout changed|Git metadata|saved (folder|list|path)/i.test(
					reason,
				)
			) {
				session.needsReload = true;
				setState(null);
				setError(
					completed
						? "Git completed the command, but the result was unreadable. Retry to check the current selection."
						: timedOut
							? "Git may still be running. Retry to read the current selection before making changes."
							: reason,
				);
			} else {
				setFailure(reason);
				toast.error(reason, { duration: 8000 });
			}
			return false;
		} finally {
			if (active.current === session) {
				session.pending = false;
				setBusyAction(null);
			}
		}
	}

	return {
		failure,
		clearFailure: () => setFailure(null),
		busyAction,
		error,
		isLoading,
		load,
		run,
		state,
	};
}

async function decodeState(state: SparseCheckoutState) {
	if (!state.patternTextGzipBase64) return state;
	return {
		...state,
		patternText: await decodeGzipBase64(state.patternTextGzipBase64),
		patternTextGzipBase64: "",
	};
}

function message(error: unknown, fallback: string) {
	return error instanceof Error && error.message ? error.message : fallback;
}
