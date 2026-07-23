import { useCallback, useEffect, useState } from "react";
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
import type {
	GitRepositoryOperationKind,
	WorkingTreeChangesResponse,
} from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitMutationTimeoutMs } from "@/lib/gitMutationTimeout";
import { toast } from "@/lib/toast";
import { repositoryOperationLabel } from "./RepositoryOperationPresentation";
import { RepositoryOperationStatus } from "./RepositoryOperationStatus";

export function RepositoryOperationBanner({
	conflictCount,
	onRefresh,
	onRepositoryChanged,
	repositoryId,
	workingTreeCount,
	workingTreeRevision,
}: {
	conflictCount: number;
	onRefresh: () => Promise<void> | void;
	onRepositoryChanged: () => Promise<void> | void;
	repositoryId: string;
	workingTreeCount: number;
	workingTreeRevision: WorkingTreeChangesResponse | null;
}) {
	const [abortOpen, setAbortOpen] = useState(false);
	const [error, setError] = useState<string | null>(null);
	const [isBusy, setIsBusy] = useState(false);
	const [operation, setOperation] = useState<GitRepositoryOperationKind | null>(
		null,
	);
	const loadOperation = useCallback(async () => {
		try {
			const response = await sendRequestWithResponse({
				arguments: { repositoryId },
				commandType: "GetRepositoryOperationState",
			});
			setOperation(response.operation);
			setError(null);
		} catch (loadError) {
			setError(
				loadError instanceof Error
					? loadError.message
					: "Could not read the repository operation state.",
			);
		}
	}, [repositoryId]);

	useEffect(() => {
		void workingTreeRevision;
		if (workingTreeCount >= 0) {
			void loadOperation();
		}
	}, [loadOperation, workingTreeCount, workingTreeRevision]);

	if (!operation && !error) {
		return null;
	}

	const label = operation
		? repositoryOperationLabel(operation)
		: "Repository operation";
	const refreshAfterMutation = async () => {
		await Promise.all([onRefresh(), onRepositoryChanged()]);
		await loadOperation();
	};
	const continueOperation = async () => {
		if (!operation || isBusy || conflictCount > 0) {
			return;
		}

		setIsBusy(true);
		setError(null);
		const toastId = toast.loading(`Continuing ${label.toLowerCase()}`);
		try {
			const response = await sendRequestWithResponse(
				{
					arguments: { operation, repositoryId },
					commandType: "ContinueRepositoryOperation",
				},
				{ timeoutMs: gitMutationTimeoutMs },
			);
			if (response.isCompleted) {
				toast.success(`${label} completed`, { id: toastId });
			} else {
				toast.warning(`${label} paused again`, {
					description: response.message ?? "Resolve the remaining conflicts.",
					id: toastId,
				});
			}
			await refreshAfterMutation();
		} catch (continueError) {
			const message =
				continueError instanceof Error
					? continueError.message
					: `Could not continue the ${label.toLowerCase()}.`;
			setError(message);
			toast.error(message, { id: toastId });
		} finally {
			setIsBusy(false);
		}
	};
	const abortOperation = async () => {
		if (!operation || isBusy) {
			return;
		}

		setIsBusy(true);
		setError(null);
		const toastId = toast.loading(`Aborting ${label.toLowerCase()}`);
		try {
			await sendRequestWithResponse(
				{
					arguments: { operation, repositoryId },
					commandType: "AbortRepositoryOperation",
				},
				{ timeoutMs: gitMutationTimeoutMs },
			);
			setAbortOpen(false);
			toast.success(`${label} aborted`, { id: toastId });
			await refreshAfterMutation();
		} catch (abortError) {
			const message =
				abortError instanceof Error
					? abortError.message
					: `Could not abort the ${label.toLowerCase()}.`;
			setError(message);
			toast.error(message, { id: toastId });
		} finally {
			setIsBusy(false);
		}
	};

	return (
		<>
			<RepositoryOperationStatus
				conflictCount={conflictCount}
				error={error}
				isBusy={isBusy}
				label={label}
				onAbort={() => setAbortOpen(true)}
				onContinue={() => void continueOperation()}
				operation={operation}
			/>
			<AlertDialog open={abortOpen} onOpenChange={setAbortOpen}>
				<AlertDialogContent>
					<AlertDialogHeader>
						<AlertDialogMedia className="bg-destructive/10 text-destructive">
							<X aria-hidden="true" />
						</AlertDialogMedia>
						<AlertDialogTitle>
							Abort the {label.toLowerCase()}?
						</AlertDialogTitle>
						<AlertDialogDescription>
							Git will restore the branch and working tree to their state before
							the {label.toLowerCase()} started.
						</AlertDialogDescription>
					</AlertDialogHeader>
					<AlertDialogFooter>
						<AlertDialogCancel disabled={isBusy}>
							Keep resolving
						</AlertDialogCancel>
						<AlertDialogAction
							disabled={isBusy}
							onClick={() => void abortOperation()}
							variant="destructive"
						>
							{isBusy ? "Aborting" : `Abort ${label.toLowerCase()}`}
						</AlertDialogAction>
					</AlertDialogFooter>
				</AlertDialogContent>
			</AlertDialog>
		</>
	);
}
