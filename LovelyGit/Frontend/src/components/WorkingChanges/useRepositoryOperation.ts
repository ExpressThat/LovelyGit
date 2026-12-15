import {
	useCallback,
	useEffect,
	useLayoutEffect,
	useRef,
	useState,
} from "react";
import type {
	GitRepositoryOperationKind,
	WorkingTreeChangesResponse,
} from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitMutationTimeoutMs } from "@/lib/gitMutationTimeout";
import { type ToastId, toast } from "@/lib/toast";
import { repositoryOperationLabel } from "./RepositoryOperationPresentation";

export type OperationProps = {
	conflictCount: number;
	onRefresh: () => Promise<void> | void;
	onRepositoryChanged: () => Promise<void> | void;
	repositoryId: string;
	workingTreeCount: number;
	workingTreeRevision: WorkingTreeChangesResponse | null;
};

type Operation = { kind: GitRepositoryOperationKind; id: string };
type Action = "continue" | "abort";

// The owner is keyed to the repository. Only the latest check in this session
// may expose controls, and a notification cannot finish a pending Git command.
export function useRepositoryOperation(props: OperationProps) {
	const { repositoryId, workingTreeCount, workingTreeRevision, conflictCount } =
		props;
	const [operation, setOperation] = useState<Operation | null>(null);
	const [error, setError] = useState<string | null>(null);
	const [checkError, setCheckError] = useState<string | null>(null);
	const [confirming, setConfirming] = useState<string | null>(null);
	const [pending, setPending] = useState<Action | null>(null);
	const [checking, setChecking] = useState(false);
	const request = useRef(0);
	const active = useRef(true);
	const progress = useRef<ToastId | null>(null);
	const locked = useRef(false);

	useLayoutEffect(() => {
		active.current = true;
		return () => {
			active.current = false;
			request.current++;
			if (progress.current !== null) toast.dismiss(progress.current);
		};
	}, []);

	const check = useCallback(async () => {
		const sequence = ++request.current;
		setChecking(true);
		try {
			const state = await sendRequestWithResponse({
				commandType: "GetRepositoryOperationState",
				arguments: { repositoryId },
			});
			if (sequence !== request.current) return;
			if (!state || (state.operation && !state.operationId))
				throw new Error("Could not verify the current operation.");
			setCheckError(null);
			setOperation(
				state.operation && state.operationId
					? { kind: state.operation, id: state.operationId }
					: null,
			);
		} catch (cause) {
			if (sequence !== request.current) return;
			setOperation(null);
			setConfirming(null);
			setCheckError(
				reason(cause, "Could not read the repository operation state."),
			);
		} finally {
			if (sequence === request.current) setChecking(false);
		}
	}, [repositoryId]);

	useEffect(() => {
		void workingTreeRevision;
		if (workingTreeCount >= 0 && !locked.current) void check();
	}, [check, workingTreeCount, workingTreeRevision]);

	useEffect(() => {
		if (confirming && confirming !== operation?.id && !pending) {
			setConfirming(null);
			setError(
				"The operation changed. Review the current operation before proceeding.",
			);
		}
	}, [confirming, operation, pending]);

	const label = operation
		? repositoryOperationLabel(operation.kind)
		: "Repository operation";
	async function perform(action: Action) {
		if (!operation || locked.current || checking || !active.current) return;
		const abort = action === "abort";
		if (abort ? confirming !== operation.id : conflictCount > 0) return;

		locked.current = true;
		setPending(action);
		setError(null);
		const id = toast.loading(
			`${abort ? "Aborting" : "Continuing"} ${label.toLowerCase()}`,
		);
		progress.current = id;
		const args = {
			repositoryId,
			operation: operation.kind,
			expectedOperationId: operation.id,
		};
		const options = { timeoutMs: gitMutationTimeoutMs };
		try {
			let outcome: string;
			if (abort) {
				const result = await sendRequestWithResponse(
					{
						commandType: "AbortRepositoryOperation",
						arguments: args,
					},
					options,
				);
				if (!result)
					throw new Error(
						"Git did not acknowledge the abort. Check the repository before retrying.",
					);
				if (!active.current) return;
				outcome = `${label} aborted`;
				toast.success(outcome, { id });
			} else {
				const result = await sendRequestWithResponse(
					{
						commandType: "ContinueRepositoryOperation",
						arguments: args,
					},
					options,
				);
				if (!active.current) return;
				if (result.isCompleted) {
					outcome = `${label} completed`;
					toast.success(outcome, { id });
				} else {
					outcome = `${label} paused again`;
					toast.warning(outcome, {
						id,
						description: result.message ?? "Resolve the remaining conflicts.",
					});
				}
			}
			progress.current = null;
			setConfirming(null);
			setOperation(null);
			try {
				await Promise.all([props.onRefresh(), props.onRepositoryChanged()]);
			} catch (refreshError) {
				if (active.current)
					setError(
						`${outcome}, but refresh failed. ${reason(refreshError, "Refresh the working tree.")}`,
					);
			}
		} catch (cause) {
			if (!active.current) return;
			const failure = reason(
				cause,
				`Could not ${action} the ${label.toLowerCase()}.`,
			);
			const timedOut = failure.startsWith("Timed out waiting for '");
			const message = timedOut
				? "Git may still be running. Check the repository before trying again."
				: failure;
			if (timedOut) setConfirming(null);
			setError(message);
			toast.error(message, { id });
			progress.current = null;
		} finally {
			if (active.current) await check();
			locked.current = false;
			if (active.current) setPending(null);
		}
	}

	return {
		operation: operation?.kind ?? null,
		label,
		error: checkError ?? error,
		checking,
		pending,
		abortOpen: !!confirming && confirming === operation?.id,
		open: () => {
			if (operation && !locked.current) {
				setError(null);
				setConfirming(operation.id);
			}
		},
		close: () => {
			if (!locked.current) {
				setConfirming(null);
				setError(null);
			}
		},
		retry: () => {
			setError(null);
			void check();
		},
		perform,
	};
}

function reason(cause: unknown, fallback: string) {
	return cause instanceof Error && cause.message ? cause.message : fallback;
}
