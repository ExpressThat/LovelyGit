import { useLayoutEffect, useRef, useState } from "react";
import type { PatchPreviewResponse } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitMutationTimeoutMs } from "@/lib/gitMutationTimeout";
import { nativeDialogTimeoutMs } from "@/lib/nativeDialogTimeout";
import { toast } from "@/lib/toast";
import { waitForBrowserPaint } from "@/lib/waitForBrowserPaint";

export function usePatchApply(
	repositoryId: string | null,
	onApplied: () => void,
) {
	const [preview, setPreview] = useState<PatchPreviewResponse | null>(null);
	const [isSelecting, setIsSelecting] = useState(false);
	const [isApplying, setIsApplying] = useState(false);
	const [stageChanges, setStageChanges] = useState(false);
	const [reverse, setReverse] = useState(false);
	const [problem, setProblem] = useState<string | null>(null);
	const owner = useRef(repositoryId);
	const pending = useRef<symbol | null>(null);
	useLayoutEffect(() => {
		owner.current = repositoryId;
		setPreview(null);
		setProblem(null);
		setIsApplying(false);
		setIsSelecting(false);
		setStageChanges(false);
		setReverse(false);
		return () => {
			owner.current = null;
			pending.current = null;
		};
	}, [repositoryId]);

	async function choosePatch() {
		if (!repositoryId || owner.current !== repositoryId || pending.current)
			return;
		const request = Symbol();
		pending.current = request;
		setIsSelecting(true);
		try {
			const response = await sendRequestWithResponse(
				{ commandType: "ChoosePatchFile", arguments: { repositoryId } },
				{ timeoutMs: nativeDialogTimeoutMs },
			);
			if (pending.current !== request || !response?.selected) return;
			if (!response.reviewId || !response.path) {
				toast.error(
					"Could not verify the patch review. Choose the file again.",
				);
				return;
			}
			setPreview(response);
			setProblem(null);
			setStageChanges(false);
			setReverse(false);
		} catch (error) {
			if (pending.current === request)
				toast.error(errorMessage(error, "Could not read this patch"));
		} finally {
			if (pending.current === request) {
				pending.current = null;
				setIsSelecting(false);
			}
		}
	}

	async function applyPatch() {
		if (
			!repositoryId ||
			owner.current !== repositoryId ||
			pending.current ||
			!preview?.path ||
			!preview.reviewId
		)
			return;
		const request = Symbol();
		pending.current = request;
		setIsApplying(true);
		setProblem(null);
		try {
			await waitForBrowserPaint();
			if (pending.current !== request) return;
			await sendRequestWithResponse(
				{
					commandType: "ApplyPatch",
					arguments: {
						patchPath: preview.path,
						reviewId: preview.reviewId,
						repositoryId,
						reverse,
						stageChanges,
					},
				},
				{ timeoutMs: gitMutationTimeoutMs },
			);
			if (pending.current !== request) return;
			setPreview(null);
			toast.success(
				stageChanges ? "Patch applied and staged" : "Patch applied",
			);
			try {
				await onApplied();
			} catch {
				if (pending.current === request)
					toast.error(
						"Patch applied. Refresh the working tree to see the changes.",
					);
			}
		} catch (error) {
			if (pending.current !== request) return;
			const message = errorMessage(error, "Git could not apply this patch");
			if (message.startsWith("Timed out waiting for 'ApplyPatch'")) {
				setPreview(null);
				toast.error(
					"Git may still be running. Check the working tree and index before choosing this patch again.",
					{ duration: 12_000 },
				);
			} else {
				setProblem(message);
			}
		} finally {
			if (pending.current === request) {
				pending.current = null;
				setIsApplying(false);
			}
		}
	}

	return {
		applyPatch,
		choosePatch,
		isApplying,
		isSelecting,
		preview,
		problem,
		reverse,
		setPreview,
		setReverse,
		setStageChanges,
		stageChanges,
	};
}

function errorMessage(error: unknown, fallback: string) {
	return error instanceof Error && error.message ? error.message : fallback;
}
