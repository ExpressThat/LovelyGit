import { useEffect, useRef, useState } from "react";
import { LoaderCircle, LockKeyhole } from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import {
	Dialog,
	DialogContent,
	DialogDescription,
	DialogFooter,
	DialogHeader,
	DialogTitle,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import type { RepositoryWorktreeItem } from "@/generated/types";
import { submitWorktreeOnEnter } from "./submitWorktreeOnEnter";

export function LockWorktreeDialog({
	error,
	isBusy,
	onClose,
	onConfirm,
	worktree,
}: {
	error?: string | null;
	isBusy: boolean;
	onClose: () => void;
	onConfirm: (reason: string) => void;
	worktree: RepositoryWorktreeItem;
}) {
	const [reason, setReason] = useState("");
	const input = useRef<HTMLInputElement>(null);
	useEffect(() => {
		if (error && !isBusy) input.current?.focus();
	}, [error, isBusy]);
	return (
		<Dialog open onOpenChange={(open) => !open && !isBusy && onClose()}>
			<DialogContent
				className="max-h-[90dvh] overflow-y-auto motion-reduce:animate-none"
				showCloseButton={!isBusy}
			>
				<form
					className="min-w-0"
					onSubmit={(event) => {
						event.preventDefault();
						if (!isBusy) onConfirm(reason);
					}}
				>
					<DialogHeader>
						<DialogTitle className="flex min-w-0 items-center gap-2 pr-5 [overflow-wrap:anywhere]">
							<LockKeyhole
								aria-hidden="true"
								className="size-5 text-amber-500"
							/>
							Lock {worktree.branchName ?? "worktree"}
						</DialogTitle>
						<DialogDescription>
							Prevent Git from pruning or moving this linked worktree while it
							is temporarily unavailable.
						</DialogDescription>
					</DialogHeader>
					<label
						className="grid gap-2 py-4 text-sm"
						htmlFor="worktree-lock-reason"
					>
						<span className="font-medium">Reason (optional)</span>
						<Input
							ref={input}
							onKeyDown={submitWorktreeOnEnter}
							autoFocus
							disabled={isBusy}
							id="worktree-lock-reason"
							onChange={(event) => setReason(event.currentTarget.value)}
							onInput={(event) => setReason(event.currentTarget.value)}
							placeholder="For example: external drive disconnected"
							value={reason}
						/>
					</label>
					{error && (
						<p className="mb-3 text-sm [overflow-wrap:anywhere]" role="alert">
							{error}
						</p>
					)}
					<DialogFooter>
						<Button
							disabled={isBusy}
							onClick={onClose}
							type="button"
							variant="outline"
						>
							Cancel
						</Button>
						<Button disabled={isBusy} type="submit">
							{isBusy ? (
								<LoaderCircle className="animate-spin" />
							) : (
								<LockKeyhole />
							)}
							{isBusy ? "Locking" : "Lock worktree"}
						</Button>
					</DialogFooter>
				</form>
			</DialogContent>
		</Dialog>
	);
}
