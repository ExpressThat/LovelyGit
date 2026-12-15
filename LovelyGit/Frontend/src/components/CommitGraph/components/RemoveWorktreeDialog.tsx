import { useRef, useState } from "react";
import {
	LoaderCircle,
	ShieldAlert,
	Trash2,
} from "@/components/icons/lovelyIcons";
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
import type { RepositoryWorktreeItem } from "@/generated/types";
import {
	type CommitDraft,
	hasCommitDraft,
	useCommitDraft,
} from "@/lib/commitDrafts";
import { AnimatePresence, motion, useReducedMotion } from "@/lib/motion";
import { MutationOptionToggle } from "./MutationOptionToggle";

export function RemoveWorktreeDialog({
	isBusy,
	tabId,
	error,
	onClose,
	onConfirm,
	worktree,
}: {
	isBusy: boolean;
	tabId?: string | null;
	error?: string | null;
	onClose: () => void;
	onConfirm: (force: boolean, confirmedDraft?: CommitDraft) => void;
	worktree: RepositoryWorktreeItem;
}) {
	const [force, setForce] = useState(false);
	const keep = useRef<HTMLButtonElement>(null);
	const draft = useCommitDraft(tabId ?? "");
	const needsConsent = Boolean(tabId && hasCommitDraft(draft));
	const [approved, setApproved] = useState<CommitDraft | null>(null);
	const blocked = Boolean(
		draft.pending ||
			draft.closing ||
			worktree.isLocked ||
			worktree.isCurrent ||
			worktree.isMain,
	);
	const canRemove =
		!isBusy && !blocked && (!needsConsent || approved === draft);
	const reduceMotion = useReducedMotion();
	return (
		<AlertDialog open onOpenChange={(open) => !open && !isBusy && onClose()}>
			<AlertDialogContent
				initialFocus={keep}
				className="max-h-[90dvh] overflow-y-auto motion-reduce:animate-none"
			>
				<AlertDialogHeader>
					<AlertDialogMedia className="bg-destructive/10 text-destructive">
						<Trash2 aria-hidden="true" />
					</AlertDialogMedia>
					<AlertDialogTitle className="[overflow-wrap:anywhere]">
						Remove {worktree.branchName ?? "detached"} worktree?
					</AlertDialogTitle>
					<AlertDialogDescription>
						Git deletes this linked folder and its worktree metadata.{" "}
						{worktree.branchName
							? "The branch and its commits remain available."
							: "This checkout is detached. Create a branch first to keep its commits reachable."}
						{tabId && " This also closes its saved tab."}
					</AlertDialogDescription>
				</AlertDialogHeader>
				<div className="grid min-w-0 gap-3 rounded-lg border bg-card p-3 text-card-foreground">
					<span
						className="block min-w-0 select-text font-mono text-xs [overflow-wrap:anywhere]"
						title={worktree.path}
					>
						{worktree.path}
					</span>
					{worktree.detachedHead && (
						<code className="break-all text-xs">{worktree.detachedHead}</code>
					)}
					{!isBusy && blocked && (
						<p role="status" className="text-sm font-medium">
							{worktree.isMain
								? "You cannot remove the primary worktree."
								: draft.pending
									? "A commit is running in this worktree. Wait for it to finish."
									: draft.closing
										? "This tab is already closing."
										: worktree.isLocked
											? "Unlock this worktree before removing it."
											: "You cannot remove the current worktree."}
						</p>
					)}
					{needsConsent && (
						<>
							<p className="text-sm">
								The saved tab has an unsent commit or amend draft. Removing the
								worktree discards it.
							</p>
							<MutationOptionToggle
								id="discard-worktree-draft"
								accessibleName="Discard unsent commit and amend drafts"
								checked={approved === draft || (isBusy && approved !== null)}
								disabled={isBusy || blocked}
								onCheckedChange={(checked) =>
									setApproved(checked ? draft : null)
								}
							>
								Discard unsent commit and amend drafts
							</MutationOptionToggle>
						</>
					)}
					<MutationOptionToggle
						disabled={isBusy || blocked}
						accessibleName="Force remove worktree with changes"
						checked={force}
						icon={
							<ShieldAlert
								aria-hidden="true"
								className="size-4 text-foreground"
							/>
						}
						id="toggle-force-remove-worktree"
						onCheckedChange={setForce}
					>
						Force removal if files have changes
					</MutationOptionToggle>
					<AnimatePresence initial={false}>
						{force ? (
							<motion.p
								animate={{ height: "auto", opacity: 1, y: 0 }}
								className="overflow-hidden text-foreground text-xs font-semibold"
								exit={{ height: 0, opacity: 0, y: reduceMotion ? 0 : -4 }}
								initial={{ height: 0, opacity: 0, y: reduceMotion ? 0 : -4 }}
							>
								Uncommitted files in this worktree will be permanently deleted.
							</motion.p>
						) : null}
					</AnimatePresence>
				</div>
				{error && (
					<p className="text-sm [overflow-wrap:anywhere]" role="alert">
						{error}
					</p>
				)}
				<AlertDialogFooter className="flex-col sm:flex-col">
					<AlertDialogCancel ref={keep} disabled={isBusy}>
						Keep worktree
					</AlertDialogCancel>
					<AlertDialogAction
						disabled={!canRemove}
						className="text-foreground focus-visible:outline-2 focus-visible:outline-ring"
						onClick={() => {
							if (!canRemove) return;
							if (needsConsent) onConfirm(force, draft);
							else onConfirm(force);
						}}
						variant="destructive"
					>
						{isBusy ? (
							<LoaderCircle
								aria-hidden="true"
								className="motion-safe:animate-spin"
							/>
						) : (
							<Trash2 aria-hidden="true" />
						)}
						{isBusy
							? "Removing"
							: force
								? "Force remove worktree"
								: "Remove worktree"}
					</AlertDialogAction>
				</AlertDialogFooter>
			</AlertDialogContent>
		</AlertDialog>
	);
}
