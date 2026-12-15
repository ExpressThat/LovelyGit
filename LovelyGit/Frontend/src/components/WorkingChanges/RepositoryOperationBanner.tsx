import { useLayoutEffect, useRef } from "react";
import { X } from "@/components/icons/lovelyIcons";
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
import { Button } from "@/components/ui/button";
import { RepositoryOperationStatus } from "./RepositoryOperationStatus";
import {
	type OperationProps,
	useRepositoryOperation,
} from "./useRepositoryOperation";

export function RepositoryOperationBanner(props: OperationProps) {
	return <OperationSession key={props.repositoryId} {...props} />;
}

function OperationSession(props: OperationProps) {
	const state = useRepositoryOperation(props);
	const { operation, error, checking, abortOpen, pending, label } = state;
	const keep = useRef<HTMLButtonElement>(null);
	useLayoutEffect(() => {
		if (abortOpen && error && !pending) keep.current?.focus();
	}, [abortOpen, error, pending]);
	if (!operation) {
		if (!error) return null;
		return (
			<div className="flex flex-wrap items-center gap-2 rounded-lg border bg-card p-3 text-xs text-foreground">
				<p
					role="alert"
					className="min-w-0 flex-1 basis-48 [overflow-wrap:anywhere]"
				>
					{error}
				</p>
				<Button
					size="sm"
					variant="outline"
					type="button"
					disabled={checking}
					onClick={state.retry}
				>
					Retry operation check
				</Button>
			</div>
		);
	}

	return (
		<>
			<RepositoryOperationStatus
				conflictCount={props.conflictCount}
				error={abortOpen ? null : error}
				isBusy={!!pending}
				isChecking={checking}
				isAborting={pending === "abort"}
				label={label}
				onAbort={state.open}
				onContinue={() => void state.perform("continue")}
				operation={operation}
			/>
			<AlertDialog
				open={abortOpen}
				onOpenChange={(open) => {
					if (!open) state.close();
				}}
			>
				<AlertDialogContent className="max-h-[90vh] overflow-y-auto">
					<AlertDialogHeader>
						<AlertDialogMedia className="bg-destructive/10 text-destructive">
							<X aria-hidden="true" />
						</AlertDialogMedia>
						<AlertDialogTitle>
							Abort the {label.toLowerCase()}?
						</AlertDialogTitle>
						<AlertDialogDescription>
							Git will try to restore the branch and working tree to their state
							before the {label.toLowerCase()} started. You may lose edits made
							while resolving conflicts.
						</AlertDialogDescription>
					</AlertDialogHeader>
					{error && (
						<p
							role="alert"
							className="max-h-36 overflow-auto rounded-md border border-destructive/40 bg-destructive/10 p-2 text-sm text-foreground [overflow-wrap:anywhere]"
						>
							{error}
						</p>
					)}
					<AlertDialogFooter>
						<AlertDialogCancel ref={keep} disabled={!!pending}>
							Keep resolving
						</AlertDialogCancel>
						<AlertDialogAction
							className="text-foreground focus-visible:outline-2 focus-visible:outline-ring"
							disabled={!!pending || checking}
							onClick={() => void state.perform("abort")}
							variant="destructive"
						>
							{pending === "abort"
								? "Aborting"
								: `Abort ${label.toLowerCase()}`}
						</AlertDialogAction>
					</AlertDialogFooter>
				</AlertDialogContent>
			</AlertDialog>
		</>
	);
}
