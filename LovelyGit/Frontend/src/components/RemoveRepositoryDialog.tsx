import { type RefObject, useRef, useState } from "react";
import { LoaderCircle, Trash2 } from "@/components/icons/lovelyIcons";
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
import type { KnownGitRepository } from "@/generated/types";
import {
	type CommitDraft,
	hasCommitDraft,
	useCommitDraft,
} from "@/lib/commitDrafts";
import { getPathTail } from "@/lib/utils";

export function RemoveRepositoryDialog({
	repository,
	returnFocus,
	onClose,
	onRemove,
}: {
	repository: KnownGitRepository;
	returnFocus?: RefObject<HTMLButtonElement | null>;
	onClose: () => void;
	onRemove: (confirmed?: CommitDraft) => Promise<void>;
}) {
	const keep = useRef<HTMLButtonElement>(null);
	const draft = useCommitDraft(repository.id);
	const discard = hasCommitDraft(draft);
	const [removing, setRemoving] = useState(false);
	const [error, setError] = useState<string | null>(null);
	const busy = removing || draft.closing;
	const label =
		repository.name || getPathTail(repository.path ?? "") || "Repository";

	async function remove() {
		if (busy || draft.pending) return;
		setRemoving(true);
		setError(null);
		try {
			if (discard) await onRemove(draft);
			else await onRemove();
			onClose();
		} catch (failure) {
			setError(
				failure instanceof Error && failure.message
					? failure.message
					: "Could not remove the repository.",
			);
		} finally {
			setRemoving(false);
		}
	}

	return (
		<AlertDialog
			open
			onOpenChange={(open) => {
				if (!open && !removing) onClose();
			}}
		>
			<AlertDialogContent
				initialFocus={keep}
				finalFocus={returnFocus}
				className="max-h-[90dvh] overflow-y-auto motion-reduce:animate-none"
			>
				<AlertDialogHeader>
					<AlertDialogMedia className="bg-destructive/10 text-destructive">
						<Trash2 aria-hidden="true" />
					</AlertDialogMedia>
					<AlertDialogTitle className="[overflow-wrap:anywhere]">
						Remove {label} from LovelyGit?
					</AlertDialogTitle>
					<AlertDialogDescription>
						This closes its LovelyGit tab and removes it from recent
						repositories. Files on disk are not changed.
						{discard && (
							<strong className="mt-2 block text-foreground">
								Any unsent commit and amend drafts for this repository will be
								discarded.
							</strong>
						)}
					</AlertDialogDescription>
				</AlertDialogHeader>
				<code className="break-all rounded-md border bg-card p-3 text-xs text-card-foreground">
					{repository.path}
				</code>
				{draft.pending && (
					<p role="status" className="text-sm">
						Wait for the commit to finish before removing this repository.
					</p>
				)}
				{error && (
					<p role="alert" className="text-sm [overflow-wrap:anywhere]">
						{error}
					</p>
				)}
				<AlertDialogFooter className="flex-col sm:flex-col">
					<AlertDialogCancel ref={keep} disabled={removing}>
						Keep repository
					</AlertDialogCancel>
					<AlertDialogAction
						disabled={busy || Boolean(draft.pending)}
						onClick={() => void remove()}
						variant="destructive"
						className="h-auto min-h-8 whitespace-normal text-foreground focus-visible:outline-2 focus-visible:outline-ring"
					>
						{busy ? (
							<LoaderCircle
								aria-hidden="true"
								className="motion-safe:animate-spin"
							/>
						) : (
							<Trash2 aria-hidden="true" />
						)}
						{busy
							? "Removing…"
							: discard
								? "Discard draft and remove"
								: "Remove from LovelyGit"}
					</AlertDialogAction>
				</AlertDialogFooter>
			</AlertDialogContent>
		</AlertDialog>
	);
}
