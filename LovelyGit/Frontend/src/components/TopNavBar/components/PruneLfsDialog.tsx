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

export function PruneLfsDialog({
	busy,
	failure,
	onConfirm,
	onCancel,
}: {
	busy: boolean;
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
				className="max-h-[90dvh] overflow-y-auto motion-reduce:animate-none data-[size=default]:max-w-[calc(100%-2rem)] data-[size=default]:sm:max-w-md"
			>
				<AlertDialogHeader>
					<AlertDialogTitle>Prune the local LFS cache?</AlertDialogTitle>
					<AlertDialogDescription>
						Git LFS will remove unused local objects. You may need to download
						them again to open older revisions.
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
						Pruning local cache…
					</p>
				)}
				<AlertDialogFooter>
					<AlertDialogCancel ref={cancel} disabled={busy}>
						Cancel
					</AlertDialogCancel>
					<AlertDialogAction
						disabled={busy}
						variant="destructive"
						className="text-foreground"
						onClick={onConfirm}
					>
						Prune cache
					</AlertDialogAction>
				</AlertDialogFooter>
			</AlertDialogContent>
		</AlertDialog>
	);
}
