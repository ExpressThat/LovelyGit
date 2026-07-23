import type { Ref } from "react";
import {
	ChevronDown,
	ChevronUp,
	GitCommitHorizontal,
	LoaderCircle,
	PencilLine,
	Undo2,
} from "@/components/icons/lovelyIcons";
import { Switch } from "@/components/ui/switch";
import { AnimatePresence, motion, useReducedMotion } from "@/lib/motion";
import { CommitIdentityControl } from "./CommitIdentityControl";
import { ActionButton } from "./WorkingChangesPanelParts";

const COMMIT_TITLE_LIMIT = 72;

export function CommitStagedForm({
	canCommit,
	commitBody,
	commitTitle,
	isBusy,
	isExpanded = true,
	isAmending,
	isCommitting,
	isLoadingAmendMessage,
	isSigningCommit,
	onAmendChange,
	onCommit,
	onCommitBodyChange,
	onCommitTitleChange,
	onExpandedChange = () => undefined,
	onSigningChange,
	onUndo,
	repositoryId,
	stagedCount = 0,
	undoButtonRef,
}: {
	canCommit: boolean;
	commitBody: string;
	commitTitle: string;
	isBusy: boolean;
	isExpanded?: boolean;
	isAmending: boolean;
	isCommitting: boolean;
	isLoadingAmendMessage: boolean;
	isSigningCommit: boolean;
	onAmendChange: (enabled: boolean) => void;
	onCommit: () => void;
	onCommitBodyChange: (value: string) => void;
	onCommitTitleChange: (value: string) => void;
	onExpandedChange?: (expanded: boolean) => void;
	onSigningChange: (enabled: boolean) => void;
	onUndo: () => void;
	repositoryId: string;
	stagedCount?: number;
	undoButtonRef?: Ref<HTMLButtonElement>;
}) {
	const reduceMotion = useReducedMotion();
	if (!isExpanded) {
		return (
			<section className="rounded-md border bg-card px-3 py-2">
				<button
					aria-expanded="false"
					className="flex w-full items-center gap-2 text-left text-xs font-semibold text-foreground"
					onClick={() => onExpandedChange(true)}
					type="button"
				>
					<GitCommitHorizontal aria-hidden="true" size={15} />
					<span className="flex-1">Commit staged changes</span>
					<span className="rounded-full bg-muted px-2 py-0.5 font-normal text-muted-foreground">
						{stagedCount} staged
					</span>
					<ChevronDown aria-hidden="true" className="size-3.5" />
				</button>
			</section>
		);
	}
	return (
		<section className="space-y-2 rounded-md border bg-card p-3">
			<div className="flex items-center gap-2 text-xs font-semibold text-foreground">
				{isAmending ? (
					<PencilLine aria-hidden="true" size={15} />
				) : (
					<GitCommitHorizontal aria-hidden="true" size={15} />
				)}
				<span>
					{isAmending ? "Amend last commit" : "Commit staged changes"}
				</span>
				<button
					aria-label="Collapse commit composer"
					className="ml-auto rounded p-1 text-muted-foreground hover:bg-accent hover:text-accent-foreground"
					onClick={() => onExpandedChange(false)}
					type="button"
				>
					<ChevronUp aria-hidden="true" className="size-3.5" />
				</button>
			</div>
			<div className="relative min-h-36 rounded-md border bg-background px-3 py-2 focus-within:border-sky-500">
				<div
					className={`absolute right-3 top-2 font-mono text-xs ${
						commitTitle.length > COMMIT_TITLE_LIMIT
							? "text-destructive"
							: "text-muted-foreground"
					}`}
				>
					{COMMIT_TITLE_LIMIT - commitTitle.length}
				</div>
				<label className="block pr-12">
					<span className="sr-only">Commit title</span>
					<input
						autoComplete="new-password"
						className="h-8 w-full border-0 bg-transparent p-0 text-lg text-foreground outline-none placeholder:text-muted-foreground"
						disabled={isBusy}
						onChange={(event) => onCommitTitleChange(event.target.value)}
						placeholder="Title"
						type="text"
						value={commitTitle}
					/>
				</label>
				<label className="block">
					<span className="sr-only">Commit body</span>
					<textarea
						autoComplete="new-password"
						className="min-h-24 w-full resize-none border-0 bg-transparent p-0 text-sm text-muted-foreground outline-none placeholder:text-muted-foreground"
						disabled={isBusy}
						onChange={(event) => onCommitBodyChange(event.target.value)}
						placeholder="Body"
						value={commitBody}
					/>
				</label>
			</div>
			<CommitIdentityControl disabled={isBusy} repositoryId={repositoryId} />
			<label
				className="flex cursor-pointer items-center justify-between gap-3 rounded-md border bg-background px-3 py-2"
				htmlFor="amend-last-commit"
			>
				<span className="grid gap-0.5">
					<span className="font-medium text-xs">Amend last commit</span>
					<span className="text-muted-foreground text-xs">
						Rewrite HEAD with this message and any staged changes.
					</span>
				</span>
				{isLoadingAmendMessage ? (
					<LoaderCircle
						aria-label="Loading last commit"
						className="animate-spin"
						size={16}
					/>
				) : (
					<Switch
						checked={isAmending}
						disabled={isBusy}
						id="amend-last-commit"
						onCheckedChange={onAmendChange}
					/>
				)}
			</label>
			<AnimatePresence initial={false}>
				{isAmending ? (
					<motion.p
						animate={{ opacity: 1, y: 0 }}
						className="text-amber-600 text-xs dark:text-amber-400"
						exit={{ opacity: 0, y: reduceMotion ? 0 : -3 }}
						initial={{ opacity: 0, y: reduceMotion ? 0 : -3 }}
					>
						Amending replaces the current commit and changes its hash.
					</motion.p>
				) : null}
			</AnimatePresence>
			<label
				className="flex cursor-pointer items-center justify-between gap-3 rounded-md border bg-background px-3 py-2"
				htmlFor="sign-this-commit"
			>
				<span className="grid gap-0.5">
					<span className="font-medium text-xs">Sign this commit</span>
					<span className="text-muted-foreground text-xs">
						Use the GPG or SSH signing key configured in Git.
					</span>
				</span>
				<Switch
					checked={isSigningCommit}
					disabled={isBusy}
					id="sign-this-commit"
					onCheckedChange={onSigningChange}
				/>
			</label>
			<div className="flex justify-between gap-2">
				<ActionButton
					buttonRef={undoButtonRef}
					disabled={isBusy}
					icon={<Undo2 aria-hidden="true" size={14} />}
					label="Undo last commit"
					onClick={onUndo}
				/>
				<ActionButton
					disabled={isBusy || !canCommit || commitTitle.trim().length === 0}
					icon={
						<GitCommitHorizontal
							aria-hidden="true"
							className={isCommitting ? "animate-pulse" : undefined}
							size={14}
						/>
					}
					label={
						isCommitting ? "Committing" : isAmending ? "Amend commit" : "Commit"
					}
					onClick={onCommit}
				/>
			</div>
		</section>
	);
}
