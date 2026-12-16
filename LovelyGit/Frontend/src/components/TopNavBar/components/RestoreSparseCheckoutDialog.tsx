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

export function RestoreSparseCheckoutDialog({
	busy,
	finalFocus,
	failure,
	onConfirm,
	onCancel,
}: {
	busy: boolean;
	finalFocus?: () => HTMLElement | boolean | null;
	failure: string | null;
	onConfirm: () => void;
	onCancel: () => void;
}) {
	const cancel = useRef<HTMLButtonElement>(null);
	useEffect(() => {
		if (failure && !busy) cancel.current?.focus();
	}, [failure, busy]);
	return (
		<AlertDialog
			open
			onOpenChange={(open) => {
				if (!open && !busy) onCancel();
			}}
		>
			<AlertDialogContent
				initialFocus={cancel}
				finalFocus={finalFocus}
				className="max-h-[90dvh] overflow-y-auto motion-reduce:animate-none data-[size=default]:max-w-[calc(100%-2rem)] data-[size=default]:sm:max-w-md"
			>
				<AlertDialogHeader>
					<AlertDialogTitle>Restore the full working tree?</AlertDialogTitle>
					<AlertDialogDescription>
						Git will check out all tracked files. Large repositories may need
						significantly more disk space.
					</AlertDialogDescription>
				</AlertDialogHeader>
				{failure && (
					<p
						role="alert"
						className="rounded-md border bg-card p-3 text-sm [overflow-wrap:anywhere]"
					>
						{failure}
					</p>
				)}
				{busy && (
					<p role="status" className="text-sm">
						Restoring all files…
					</p>
				)}
				<AlertDialogFooter>
					<AlertDialogCancel ref={cancel} disabled={busy}>
						Keep sparse checkout
					</AlertDialogCancel>
					<AlertDialogAction disabled={busy} onClick={onConfirm}>
						Restore all files
					</AlertDialogAction>
				</AlertDialogFooter>
			</AlertDialogContent>
		</AlertDialog>
	);
}
