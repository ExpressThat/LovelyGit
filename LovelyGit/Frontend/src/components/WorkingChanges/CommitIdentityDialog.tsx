import { type RefObject, useRef } from "react";
import {
	LoaderCircle,
	RefreshCw,
	RotateCcw,
	Save,
	UserRound,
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
import { Input } from "@/components/ui/input";
import type {
	GitCommitIdentity,
	GitIdentityValueSource,
} from "@/generated/types";
import { motion, useReducedMotion } from "@/lib/motion";
import { useCommitIdentityDraft } from "./useCommitIdentityDraft";

const sources: Record<GitIdentityValueSource, string> = {
	Missing: "Not set",
	Global: "Global settings",
	System: "System settings",
	Repository: "Repository",
	Worktree: "Worktree",
	Environment: "Environment",
};

export function CommitIdentityDialog({
	error,
	finalFocus,
	identity,
	isSaving,
	isLoading,
	clearing,
	onClear,
	onEdit,
	onOpenChange,
	onReload,
	onSave,
	open,
}: {
	error: string | null;
	finalFocus?: RefObject<HTMLElement | null>;
	identity: GitCommitIdentity | null;
	isSaving: boolean;
	isLoading: boolean;
	clearing: boolean;
	onClear: () => Promise<boolean>;
	onEdit?: () => void;
	onOpenChange: (open: boolean) => void;
	onReload: () => Promise<void>;
	onSave: (name: string, email: string) => Promise<boolean>;
	open: boolean;
}) {
	const reduce = useReducedMotion();
	const title = useRef<HTMLHeadingElement>(null);
	function reload() {
		// Move focus before unmounting Reload so the popup does not reclaim
		// it from the new Name input on the next frame.
		title.current?.focus({ preventScroll: true });
		void onReload();
	}
	const { initialFocus, name, email, ready, retry, nameInput, emailInput } =
		useCommitIdentityDraft(identity, open, isSaving, error, onEdit);
	async function save() {
		if (ready && (await onSave(name, email))) onOpenChange(false);
	}
	async function clear() {
		if (!isSaving && (await onClear())) onOpenChange(false);
	}
	const problem = error && (
		<p
			id="commit-identity-error"
			role="alert"
			className="rounded-md border bg-card p-3 text-sm [overflow-wrap:anywhere]"
		>
			{error}
		</p>
	);
	return (
		<Dialog
			onOpenChange={(next) => !isSaving && onOpenChange(next)}
			open={open}
		>
			<DialogContent
				initialFocus={initialFocus}
				finalFocus={finalFocus}
				showCloseButton={!isSaving}
				className="flex max-h-[88dvh] min-w-0 flex-col gap-4 overflow-y-auto motion-reduce:animate-none sm:max-w-md"
			>
				<DialogHeader>
					<DialogTitle
						ref={title}
						tabIndex={-1}
						className="flex items-center gap-2"
					>
						<UserRound aria-hidden="true" className="size-5 text-primary" />
						Commit identity
					</DialogTitle>
					<DialogDescription>
						Choose the author for future commits in this repository and its
						linked worktrees.
					</DialogDescription>
				</DialogHeader>
				{isLoading ? (
					<p role="status">Reading commit identity…</p>
				) : !identity ? (
					<>
						{problem}
						<DialogFooter>
							<Button type="button" ref={retry} onClick={reload}>
								<RefreshCw aria-hidden="true" /> Reload identity
							</Button>
						</DialogFooter>
					</>
				) : (
					<form
						className="grid min-w-0 gap-4"
						noValidate
						onSubmit={(event) => {
							event.preventDefault();
							event.stopPropagation();
							void save();
						}}
					>
						<motion.div
							animate={{ y: 0 }}
							className="grid min-w-0 gap-3"
							initial={reduce ? false : { y: 6 }}
							transition={{ duration: reduce ? 0 : 0.16 }}
						>
							<div className="grid min-w-0 gap-1.5">
								<div className="flex flex-wrap justify-between gap-1 text-xs">
									<label className="font-medium" htmlFor="commit-author-name">
										Name
									</label>
									<span
										id="commit-name-source"
										className="text-popover-foreground"
									>
										{sources[identity.nameSource]}
									</span>
								</div>
								<Input
									{...nameInput}
									aria-describedby="commit-name-source"
									aria-label="Name"
									disabled={isSaving}
									id="commit-author-name"
									autoComplete="off"
									placeholder="Ada Lovelace"
								/>
							</div>
							<div className="grid min-w-0 gap-1.5">
								<div className="flex flex-wrap justify-between gap-1 text-xs">
									<label className="font-medium" htmlFor="commit-author-email">
										Email
									</label>
									<span
										id="commit-email-source"
										className="text-popover-foreground"
									>
										{sources[identity.emailSource]}
									</span>
								</div>
								<Input
									{...emailInput}
									aria-describedby="commit-email-source"
									aria-label="Email"
									disabled={isSaving}
									id="commit-author-email"
									autoComplete="off"
									type="email"
									placeholder="ada@example.com"
								/>
							</div>
							{problem}
							{isSaving ? (
								<p role="status" className="text-sm">
									{clearing
										? "Restoring Git defaults…"
										: "Saving commit identity…"}
								</p>
							) : (
								<p className="text-muted-foreground text-xs">
									The labels show where Git gets each value. Saving changes only
									the repository settings.
								</p>
							)}
						</motion.div>
						<DialogFooter className="gap-2 sm:justify-between">
							{identity.hasRepositoryOverride && (
								<Button
									disabled={isSaving}
									id="clear-commit-identity"
									onClick={() => void clear()}
									type="button"
									variant="ghost"
								>
									<RotateCcw aria-hidden="true" />
									Use Git defaults
								</Button>
							)}
							<Button
								disabled={!ready}
								id="save-commit-identity"
								type="submit"
								className="sm:ml-auto"
							>
								{isSaving && !clearing ? (
									<LoaderCircle
										aria-hidden="true"
										className="motion-safe:animate-spin"
									/>
								) : (
									<Save aria-hidden="true" />
								)}
								Save for this repository
							</Button>
						</DialogFooter>
					</form>
				)}
			</DialogContent>
		</Dialog>
	);
}
