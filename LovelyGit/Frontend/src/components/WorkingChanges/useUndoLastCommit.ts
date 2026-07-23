import { type RefObject, useLayoutEffect, useRef, useState } from "react";
import type { HeadCommitMessageResponse } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitMutationTimeoutMs } from "@/lib/gitMutationTimeout";
import { toast } from "@/lib/toast";

export function useUndoLastCommit({
	onSuccess,
	repositoryId,
}: {
	onSuccess: (message: HeadCommitMessageResponse) => Promise<void> | void;
	repositoryId: string;
}) {
	const [preview, setPreview] = useState<HeadCommitMessageResponse | null>(
		null,
	);
	const [error, setError] = useState<string | null>(null);
	const [isLoading, setIsLoading] = useState(false);
	const [isUndoing, setIsUndoing] = useState(false);
	const [isOpen, setIsOpen] = useState(false);
	const returnFocusRef = useRef<HTMLElement | null>(null);
	const restoreAfterMutationRef = useRef(false);
	const triggerRef = useRef<HTMLButtonElement>(null);

	const closeDialog = (clearFocus = true) => {
		setIsOpen(false);
		restoreUndoFocus(triggerRef, returnFocusRef, clearFocus);
	};
	useLayoutEffect(() => {
		if (isOpen || isUndoing || !restoreAfterMutationRef.current) {
			return;
		}
		restoreAfterMutationRef.current = false;
		restoreUndoFocus(triggerRef, returnFocusRef, true);
	}, [isOpen, isUndoing]);

	const open = async () => {
		returnFocusRef.current =
			document.activeElement instanceof HTMLElement
				? document.activeElement
				: null;
		setIsOpen(true);
		setIsLoading(true);
		setError(null);
		setPreview(null);
		try {
			const message = await sendRequestWithResponse({
				commandType: "GetHeadCommitMessage",
				arguments: { repositoryId },
			});
			if (!message)
				throw new Error("The repository does not have a commit to undo.");
			setPreview(message);
		} catch (reason) {
			setError(errorMessage(reason, "Failed to load the last commit."));
		} finally {
			setIsLoading(false);
		}
	};

	const confirm = async () => {
		if (!preview?.firstParentHash || isUndoing) return;
		setIsUndoing(true);
		setError(null);
		try {
			const message = await sendRequestWithResponse(
				{
					commandType: "UndoLastCommit",
					arguments: {
						expectedHeadHash: preview.hash,
						repositoryId,
					},
				},
				{ timeoutMs: gitMutationTimeoutMs },
			);
			if (!message) throw new Error("Git did not return the undone commit.");
			restoreAfterMutationRef.current = true;
			setIsOpen(false);
			toast.success(`Undid “${message.title}” and kept its changes staged`);
			try {
				await onSuccess(message);
			} catch {
				// The undo is already authoritative. Refresh state owns its own error UI.
			}
		} catch (reason) {
			setError(errorMessage(reason, "Failed to undo the last commit."));
		} finally {
			setIsUndoing(false);
		}
	};

	return {
		close: () => !isUndoing && closeDialog(),
		confirm,
		error,
		isBusy: isLoading || isUndoing,
		isLoading,
		isOpen,
		isUndoing,
		open,
		preview,
		triggerRef,
	};
}

function restoreUndoFocus(
	triggerRef: RefObject<HTMLButtonElement | null>,
	returnFocusRef: RefObject<HTMLElement | null>,
	clear: boolean,
) {
	const returnFocus = triggerRef.current ?? returnFocusRef.current;
	if (clear) returnFocusRef.current = null;
	queueMicrotask(() => {
		const currentTarget = triggerRef.current ?? returnFocus;
		if (currentTarget?.isConnected) currentTarget.focus();
	});
}

function errorMessage(reason: unknown, fallback: string) {
	return reason instanceof Error ? reason.message : fallback;
}
