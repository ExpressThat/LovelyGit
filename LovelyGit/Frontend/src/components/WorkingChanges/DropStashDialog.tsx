import type { RefObject } from "react";
import { Trash2 } from "@/components/icons/lovelyIcons";
import {
	AlertDialog,
	AlertDialogAction,
	AlertDialogCancel,
	AlertDialogContent,
	AlertDialogDescription,
	AlertDialogFooter,
	AlertDialogHeader,
	AlertDialogMedia,
	AlertDialogTitle,
} from "@/components/ui/alert-dialog";
import { type RepositoryStashItem, StashAction } from "@/generated/types";

import { gitTextForDisplay } from "@/lib/gitTextDisplay";

export function DropStashDialog({
	busyAction,
	finalFocus,
	onConfirm,
	onTargetChange,
	target,
}: {
	busyAction: StashAction | null;
	finalFocus?: RefObject<HTMLElement | null>;
	onConfirm: (target: RepositoryStashItem) => void;
	onTargetChange: (target: RepositoryStashItem | null) => void;
	target: RepositoryStashItem | null;
}) {
	const dropping = busyAction === StashAction.Drop;
	return (
		<AlertDialog
			onOpenChange={(isOpen) => {
				if (!isOpen && !dropping) onTargetChange(null);
			}}
			open={target !== null}
		>
			<AlertDialogContent finalFocus={finalFocus}>
				<AlertDialogHeader>
					<AlertDialogMedia className="bg-destructive/10 text-foreground">
						<Trash2 aria-hidden="true" />
					</AlertDialogMedia>
					<AlertDialogTitle>Delete this stash?</AlertDialogTitle>
					<AlertDialogDescription>
						{target?.selector} will be permanently removed from the repository
						reflog.
					</AlertDialogDescription>
				</AlertDialogHeader>
				{target && (
					<div className="min-w-0 rounded-md border bg-card p-3">
						<p className="max-h-28 overflow-y-auto text-sm [overflow-wrap:anywhere]">
							{gitTextForDisplay(target.message || "Stashed working changes")}
						</p>
						<p className="mt-1 break-all font-mono text-muted-foreground text-xs">
							{target.commitHash}
						</p>
					</div>
				)}
				<AlertDialogFooter>
					<AlertDialogCancel disabled={dropping}>Cancel</AlertDialogCancel>
					<AlertDialogAction
						disabled={!target || dropping}
						onClick={(event) => {
							event.preventDefault();
							if (target) onConfirm(target);
						}}
						className="text-foreground"
						variant="destructive"
					>
						Delete stash
					</AlertDialogAction>
				</AlertDialogFooter>
			</AlertDialogContent>
		</AlertDialog>
	);
}
