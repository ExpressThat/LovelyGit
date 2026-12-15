import { useState } from "react";
import { SearchCode } from "@/components/icons/lovelyIcons";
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
import type { CommitGraphRow } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitTextForDisplay } from "@/lib/gitTextDisplay";
import { toast } from "@/lib/toast";
import { shortHash } from "../utils/format";

export function StartBisectDialog({
	commit,
	onOpenChange,
	onRepositoryChanged,
	repositoryId,
}: {
	commit: CommitGraphRow | null;
	onOpenChange: (open: boolean) => void;
	onRepositoryChanged: () => void;
	repositoryId: string | null;
}) {
	const [isStarting, setIsStarting] = useState(false);
	const [failure, setFailure] = useState<string | null>(null);
	const start = async () => {
		if (!commit || !repositoryId || isStarting) return;
		setIsStarting(true);
		setFailure(null);
		const toastId = toast.loading("Starting bisect session…");
		try {
			const result = await sendRequestWithResponse(
				{
					commandType: "ManageBisect",
					arguments: {
						action: "Start",
						goodCommit: commit.commit.hash,
						expectedStateId: null,
						repositoryId,
					},
				},
				{ timeoutMs: 30_000 },
			);
			onRepositoryChanged();
			toast.success(
				result.firstBadCommit
					? "First bad commit found"
					: "Bisect started at the midpoint",
				{ id: toastId },
			);
			onOpenChange(false);
		} catch (error) {
			const message =
				error instanceof Error ? error.message : "Git could not start bisect.";
			setFailure(message);
			toast.error(message, { id: toastId });
		} finally {
			setIsStarting(false);
		}
	};
	const subject = commit?.commit.message;
	return (
		<AlertDialog
			onOpenChange={(open) => {
				if (isStarting) return;
				if (!open) setFailure(null);
				onOpenChange(open);
			}}
			open={commit !== null}
		>
			<AlertDialogContent>
				<AlertDialogHeader>
					<AlertDialogMedia className="bg-primary/10 text-primary">
						<SearchCode />
					</AlertDialogMedia>
					<AlertDialogTitle>Start a bisect session?</AlertDialogTitle>
					<AlertDialogDescription>
						LovelyGit will mark the current HEAD as bad and{" "}
						<span className="font-mono text-foreground">
							{commit ? shortHash(commit.commit.hash) : "this commit"}
						</span>{" "}
						as good, then check out a midpoint if more testing is needed.
					</AlertDialogDescription>
				</AlertDialogHeader>
				{subject ? (
					<div className="rounded-md border bg-card p-3">
						<p className="text-muted-foreground text-xs">Known-good revision</p>
						<p className="mt-1 font-medium text-sm [overflow-wrap:anywhere]">
							{gitTextForDisplay(subject)}
						</p>
					</div>
				) : null}
				{failure && (
					<p role="alert" className="text-sm [overflow-wrap:anywhere]">
						{failure}
					</p>
				)}
				<AlertDialogFooter>
					<AlertDialogCancel disabled={isStarting}>Cancel</AlertDialogCancel>
					<AlertDialogAction
						disabled={isStarting || !repositoryId}
						onClick={(event) => {
							event.preventDefault();
							void start();
						}}
					>
						Start bisect
					</AlertDialogAction>
				</AlertDialogFooter>
			</AlertDialogContent>
		</AlertDialog>
	);
}
