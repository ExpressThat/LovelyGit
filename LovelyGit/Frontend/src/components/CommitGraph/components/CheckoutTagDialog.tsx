import { useLayoutEffect, useRef, useState } from "react";
import {
	GitCommitHorizontal,
	LoaderCircle,
	Tag,
} from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import {
	Dialog,
	DialogContent,
	DialogDescription,
	DialogFooter,
	DialogHeader,
	DialogTitle,
} from "@/components/ui/dialog";
import { sendRequestWithResponse } from "@/lib/commands";
import { gitMutationTimeoutMs } from "@/lib/gitMutationTimeout";
import { gitTextForDisplay } from "@/lib/gitTextDisplay";
import { motion, useReducedMotion } from "@/lib/motion";
import { toast } from "@/lib/toast";
import { useTagCheckoutReview } from "../hooks/useTagCheckoutReview";

export function CheckoutTagDialog({
	commitHash,
	onClose,
	onRepositoryChanged,
	repositoryId,
	returnFocus,
	tagName,
}: {
	commitHash: string;
	onClose: () => void;
	onRepositoryChanged: () => void;
	repositoryId: string | null;
	returnFocus?: () => HTMLElement | null;
	tagName: string;
}) {
	const [isRunning, setIsRunning] = useState(false);
	const [failure, setFailure] = useState<string | null>(null);
	const cancel = useRef<HTMLButtonElement>(null);
	const popup = useRef<HTMLDivElement>(null);
	useLayoutEffect(() => {
		if (isRunning) popup.current?.focus();
		else if (failure) cancel.current?.focus();
	}, [failure, isRunning]);
	const mounted = useRef(false);
	useLayoutEffect(() => {
		mounted.current = true;
		return () => {
			mounted.current = false;
		};
	}, []);
	const reduceMotion = useReducedMotion();
	const name = gitTextForDisplay(tagName);
	const { review, reviewError, retryReview } = useTagCheckoutReview(
		repositoryId,
		tagName,
		commitHash,
	);

	const checkout = async () => {
		if (!repositoryId || isRunning || !review) return;
		setIsRunning(true);
		setFailure(null);
		try {
			await sendRequestWithResponse(
				{
					arguments: {
						repositoryId,
						tagName,
						expectedCommitHash: review.commitHash,
					},
					commandType: "CheckoutTag",
				},
				{ timeoutMs: gitMutationTimeoutMs },
			);
		} catch (error) {
			if (!mounted.current) return;
			setFailure(
				error instanceof Error && error.message
					? gitTextForDisplay(error.message)
					: "Checkout failed.",
			);
			setIsRunning(false);
			return;
		}
		if (!mounted.current) return;
		onClose();
		toast.success(`Checked out ${name} in detached HEAD mode`);
		onRepositoryChanged();
	};
	const message = reviewError ?? failure;
	return (
		<Dialog onOpenChange={(open) => !open && !isRunning && onClose()} open>
			<DialogContent
				ref={popup}
				finalFocus={returnFocus}
				initialFocus={cancel}
				showCloseButton={false}
				className="max-h-[calc(100dvh-2rem)] min-w-0 grid-cols-[minmax(0,1fr)] overflow-y-auto sm:max-w-md"
			>
				<DialogHeader>
					<DialogTitle>Check out tag?</DialogTitle>
					<DialogDescription>
						Inspect this commit without moving your current branch.
					</DialogDescription>
				</DialogHeader>
				<motion.dl
					animate={{ opacity: 1, y: 0 }}
					className="grid min-w-0 gap-3 rounded-lg border bg-card p-4 text-card-foreground"
					initial={reduceMotion ? false : { opacity: 0, y: 4 }}
					transition={{ duration: 0.14 }}
				>
					<div className="flex min-w-0 items-start gap-2">
						<dt>
							<Tag aria-hidden="true" className="size-5 text-primary" />
							<span className="sr-only">Tag</span>
						</dt>
						<dd className="min-w-0 font-mono font-semibold [overflow-wrap:anywhere]">
							{name}
						</dd>
					</div>
					<div className="grid min-w-0 gap-1 border-t pt-3">
						<dt className="font-medium text-muted-foreground text-xs">
							Commit
						</dt>
						{review ? (
							<>
								<dd className="line-clamp-3 text-sm [overflow-wrap:anywhere]">
									{gitTextForDisplay(review.subject) || "Untitled commit"}
								</dd>
								<dd className="select-text break-all font-mono text-xs leading-relaxed">
									{review.commitHash}
								</dd>
							</>
						) : (
							<dd className="text-muted-foreground text-sm">
								{reviewError ? (
									"Unavailable"
								) : (
									<span role="status">Reading tagged commit…</span>
								)}
							</dd>
						)}
					</div>
				</motion.dl>
				<p className="text-muted-foreground text-sm">
					HEAD will be detached. Create a branch before committing changes you
					want to keep.
				</p>
				{message && (
					<p
						role="alert"
						className="rounded-md border border-destructive/50 p-3 text-sm [overflow-wrap:anywhere]"
					>
						{message}
					</p>
				)}
				{isRunning && (
					<p role="status" className="sr-only">
						Checking out {name}
					</p>
				)}
				<DialogFooter className="mx-0 mb-0 bg-transparent px-0 pb-0">
					<Button
						ref={cancel}
						variant="outline"
						disabled={isRunning}
						onClick={onClose}
						type="button"
					>
						Cancel
					</Button>
					{retryReview ? (
						<Button
							onClick={() => {
								cancel.current?.focus();
								retryReview();
							}}
							type="button"
						>
							Retry review
						</Button>
					) : (
						<Button
							disabled={!review || isRunning}
							onClick={() => void checkout()}
							type="button"
						>
							{isRunning ? (
								<LoaderCircle
									aria-hidden="true"
									className="size-4 animate-spin motion-reduce:animate-none"
								/>
							) : (
								<GitCommitHorizontal aria-hidden="true" />
							)}
							{isRunning ? "Checking out" : "Checkout detached"}
						</Button>
					)}
				</DialogFooter>
			</DialogContent>
		</Dialog>
	);
}
