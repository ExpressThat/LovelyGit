import type { RefObject } from "react";
import { FileDiff, LoaderCircle } from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import {
	Dialog,
	DialogClose,
	DialogContent,
	DialogDescription,
	DialogFooter,
	DialogHeader,
	DialogTitle,
} from "@/components/ui/dialog";
import type { PatchPreviewResponse } from "@/generated/types";
import { AnimatePresence, motion, useReducedMotion } from "@/lib/motion";
import { PatchApplyPreview } from "./PatchApplyPreview";

export function PatchApplyDialog({
	finalFocus,
	problem,
	isApplying,
	onApply,
	onOpenChange,
	onReverseChange,
	onStageChangesChange,
	preview,
	reverse,
	stageChanges,
}: {
	finalFocus?: RefObject<HTMLButtonElement | null>;
	problem?: string | null;
	isApplying: boolean;
	onApply: () => void;
	onOpenChange: (open: boolean) => void;
	onReverseChange: (checked: boolean) => void;
	onStageChangesChange: (checked: boolean) => void;
	preview: PatchPreviewResponse | null;
	reverse: boolean;
	stageChanges: boolean;
}) {
	const reduceMotion = useReducedMotion();
	return (
		<Dialog
			open={preview !== null}
			onOpenChange={(open) => {
				if (!isApplying) onOpenChange(open);
			}}
		>
			<DialogContent
				finalFocus={finalFocus}
				showCloseButton={!isApplying}
				className="max-h-[90vh] overflow-y-auto sm:max-w-2xl"
			>
				<DialogHeader>
					<DialogTitle className="flex items-center gap-2">
						<FileDiff className="size-5 text-primary" />
						Apply patch
					</DialogTitle>
					<DialogDescription
						className="min-w-0 [overflow-wrap:anywhere]"
						title={preview?.path ?? ""}
					>
						Review {preview?.fileName ?? "the selected patch"} before changing
						the current repository.
					</DialogDescription>
				</DialogHeader>
				<AnimatePresence mode="wait">
					{preview ? (
						<motion.div
							animate={{ opacity: 1, y: 0 }}
							className="min-w-0 space-y-4"
							initial={reduceMotion ? false : { opacity: 0, y: 8 }}
							key={preview.path}
							transition={{ duration: 0.16 }}
						>
							<PatchApplyPreview
								disabled={isApplying}
								onReverseChange={onReverseChange}
								onStageChangesChange={onStageChangesChange}
								preview={preview}
								reverse={reverse}
								stageChanges={stageChanges}
							/>
						</motion.div>
					) : null}
				</AnimatePresence>
				{problem && (
					<p
						role="alert"
						className="rounded-md border border-destructive/40 bg-card p-3 whitespace-pre-line text-sm text-foreground [overflow-wrap:anywhere]"
					>
						{problem}
					</p>
				)}
				<DialogFooter>
					<DialogClose
						disabled={isApplying}
						render={<Button variant="outline" />}
					>
						Cancel
					</DialogClose>
					<Button
						disabled={isApplying || !preview?.path || !preview.reviewId}
						onClick={onApply}
					>
						{isApplying ? (
							<LoaderCircle
								aria-hidden="true"
								className="motion-safe:animate-spin"
							/>
						) : (
							<FileDiff />
						)}
						{isApplying ? "Checking and applying…" : "Apply patch"}
					</Button>
				</DialogFooter>
			</DialogContent>
		</Dialog>
	);
}
