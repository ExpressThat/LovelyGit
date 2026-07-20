import { useState } from "react";
import type { PatchPreviewResponse } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitMutationTimeoutMs } from "@/lib/gitMutationTimeout";
import { nativeDialogTimeoutMs } from "@/lib/nativeDialogTimeout";
import { NativeMessageType } from "@/lib/nativeMessaging";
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

	async function choosePatch() {
		if (!repositoryId || isSelecting || isApplying) return;
		setIsSelecting(true);
		try {
			const response = await sendRequestWithResponse(
				{ commandType: NativeMessageType.ChoosePatchFile },
				{ timeoutMs: nativeDialogTimeoutMs },
			);
			if (response?.selected) {
				setPreview(response);
				setStageChanges(false);
				setReverse(false);
			}
		} catch (error) {
			toast.error(errorMessage(error, "Could not read this patch"));
		} finally {
			setIsSelecting(false);
		}
	}

	async function applyPatch() {
		if (!repositoryId || !preview?.path || isApplying) return;
		setIsApplying(true);
		try {
			await waitForBrowserPaint();
			await sendRequestWithResponse(
				{
					commandType: NativeMessageType.ApplyPatch,
					arguments: {
						patchPath: preview.path,
						repositoryId,
						reverse,
						stageChanges,
					},
				},
				{ timeoutMs: gitMutationTimeoutMs },
			);
			toast.success(
				stageChanges ? "Patch applied and staged" : "Patch applied",
			);
			setPreview(null);
			onApplied();
		} catch (error) {
			toast.error(errorMessage(error, "Git could not apply this patch"), {
				duration: 8_000,
			});
		} finally {
			setIsApplying(false);
		}
	}

	return {
		applyPatch,
		choosePatch,
		isApplying,
		isSelecting,
		preview,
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
