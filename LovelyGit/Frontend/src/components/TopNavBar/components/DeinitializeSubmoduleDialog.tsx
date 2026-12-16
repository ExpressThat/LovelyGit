import { useEffect, useRef } from "react";
import {
	AlertDialog,
	AlertDialogAction,
	AlertDialogCancel,
	AlertDialogContent,
	AlertDialogDescription,
	AlertDialogFooter,
	AlertDialogHeader,
	AlertDialogTitle,
} from "@/components/ui/alert-dialog";
import type { GitSubmodule } from "@/generated/types";
import { gitTextForDisplay } from "@/lib/gitTextDisplay";

export function DeinitializeSubmoduleDialog({
	submodule,
	busy,
	error,
	onCancel,
	onConfirm,
}: {
	submodule: GitSubmodule;
	busy: boolean;
	error: string | null;
	onCancel: () => void;
	onConfirm: () => void;
}) {
	const cancel = useRef<HTMLButtonElement>(null);
	useEffect(() => {
		if (error && !busy) cancel.current?.focus();
	}, [error, busy]);
	return (
		<AlertDialog
			open
			onOpenChange={(open) => {
				if (!open && !busy) onCancel();
			}}
		>
			<AlertDialogContent
				initialFocus={cancel}
				className="max-h-[90dvh] overflow-y-auto [overflow-wrap:anywhere] motion-reduce:animate-none data-[size=default]:max-w-[calc(100%-2rem)] data-[size=default]:sm:max-w-md"
			>
				<AlertDialogHeader>
					<AlertDialogTitle>
						Deinitialize {gitTextForDisplay(submodule.name)}?
					</AlertDialogTitle>
					<AlertDialogDescription>
						Git will remove the checked-out files. The parent repository keeps
						the recorded commit and configuration.
					</AlertDialogDescription>
				</AlertDialogHeader>
				<div className="grid min-w-0 gap-1 rounded-lg border bg-card p-3 font-mono text-xs">
					<bdi dir="ltr">{gitTextForDisplay(submodule.path)}</bdi>
					<span className="text-muted-foreground">
						Commit {submodule.currentCommit}
					</span>
				</div>
				<p className="text-sm">
					Close this submodule’s own tab and save local work first. Untracked
					and ignored files also block removal.
				</p>
				{error && (
					<p role="alert" className="rounded-md border bg-card p-3 text-sm">
						{error}
					</p>
				)}
				{busy && (
					<p role="status" className="text-sm">
						Checking local files and deinitializing…
					</p>
				)}
				<AlertDialogFooter>
					<AlertDialogCancel ref={cancel} disabled={busy}>
						Cancel
					</AlertDialogCancel>
					<AlertDialogAction
						disabled={
							busy || !submodule.reviewId || submodule.state !== "Current"
						}
						onClick={onConfirm}
						className="text-foreground focus-visible:outline-2 focus-visible:outline-ring"
						variant="destructive"
					>
						{busy ? "Deinitializing…" : "Deinitialize"}
					</AlertDialogAction>
				</AlertDialogFooter>
			</AlertDialogContent>
		</AlertDialog>
	);
}
