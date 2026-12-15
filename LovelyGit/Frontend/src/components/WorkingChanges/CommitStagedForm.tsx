import { type Ref, useId } from "react";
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
import { COMMIT_TITLE_LIMIT, commitTitleGuidance } from "./commitTitleGuidance";
import { useComposerFocus } from "./useComposerFocus";
import { ActionButton } from "./WorkingChangesPanelParts";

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
	const focus = useComposerFocus(isExpanded, onExpandedChange);
	const reduceMotion = useReducedMotion();
	const formId = useId();
	const amendDescriptionId = `${formId}-amend-description`;
	const headingId = `${formId}-heading`;
	const signingDescriptionId = `${formId}-signing-description`;
	const titleGuidanceId = `${formId}-title-guidance`;
	const titleRemaining = COMMIT_TITLE_LIMIT - commitTitle.length;
	if (!isExpanded) {
		return (
			<section
				aria-labelledby={headingId}
				className="rounded-md border bg-card px-3 py-2"
			>
				<button
					aria-expanded="false"
					ref={focus.toggle}
					className="flex w-full items-center gap-2 rounded-sm text-left text-xs font-semibold text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
					onClick={() => focus.change(true)}
					type="button"
				>
					<GitCommitHorizontal aria-hidden="true" size={15} />
					<span className="flex-1" id={headingId}>
						{isAmending ? "Amend last commit" : "Commit staged changes"}
					</span>
					{!isAmending && (commitTitle || commitBody) && (
						<span
							className="rounded border border-border bg-background px-1.5 py-0.5 font-medium text-foreground"
							title="Kept in this tab until you commit or close it"
						>
							Draft
						</span>
					)}
					<span className="rounded-full bg-muted px-2 py-0.5 font-normal text-muted-foreground">
						{stagedCount} staged
					</span>
					<ChevronDown aria-hidden="true" className="size-3.5" />
				</button>
			</section>
		);
	}
	return (
		<section
			aria-labelledby={headingId}
			className="space-y-2 rounded-md border bg-card p-3"
		>
			<div className="flex items-center gap-2 text-xs font-semibold text-foreground">
				{isAmending ? (
					<PencilLine aria-hidden="true" size={15} />
				) : (
					<GitCommitHorizontal aria-hidden="true" size={15} />
				)}
				<h2 id={headingId}>
					{isAmending ? "Amend last commit" : "Commit staged changes"}
				</h2>
				<button
					ref={focus.collapse}
					aria-label="Collapse commit composer"
					className="ml-auto rounded p-1 text-muted-foreground hover:bg-accent hover:text-accent-foreground"
					onClick={() => focus.change(false)}
					type="button"
				>
					<ChevronUp aria-hidden="true" className="size-3.5" />
				</button>
			</div>
			<div className="relative min-h-36 rounded-md border bg-background px-3 py-2 focus-within:border-ring">
				<div
					aria-hidden="true"
					className={`absolute right-3 top-2 font-mono text-xs ${
						titleRemaining < 0 ? "text-destructive" : "text-muted-foreground"
					}`}
				>
					{titleRemaining}
				</div>
				<label className="block pr-12">
					<span className="sr-only">Commit title</span>
					<input
						aria-describedby={titleGuidanceId}
						ref={focus.title}
						aria-label="Commit title"
						autoComplete="new-password"
						className="h-8 w-full border-0 bg-transparent p-0 text-lg text-foreground outline-none placeholder:text-muted-foreground"
						disabled={isBusy}
						onChange={(event) => onCommitTitleChange(event.target.value)}
						placeholder="Title"
						type="text"
						value={commitTitle}
					/>
				</label>
				<span className="sr-only" id={titleGuidanceId}>
					{commitTitleGuidance(titleRemaining)}
				</span>
				<label className="block">
					<span className="sr-only">Commit body</span>
					<textarea
						aria-label="Commit body"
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
			<div className="flex items-center justify-between gap-3 rounded-md border bg-background px-3 py-2">
				<span className="grid flex-1 gap-0.5">
					<span className="font-medium text-xs">Amend last commit</span>
					<span
						className="text-muted-foreground text-xs"
						id={amendDescriptionId}
					>
						Rewrite HEAD with this message and any staged changes.
					</span>
				</span>
				{isLoadingAmendMessage ? (
					<LoaderCircle
						aria-label="Loading last commit"
						className="animate-spin motion-reduce:animate-none"
						size={16}
					/>
				) : (
					<Switch
						aria-describedby={amendDescriptionId}
						aria-label="Amend last commit"
						checked={isAmending}
						disabled={isBusy}
						onCheckedChange={onAmendChange}
					/>
				)}
			</div>
			<AnimatePresence initial={false}>
				{isAmending ? (
					<motion.p
						animate={{ opacity: 1, y: 0 }}
						role="status"
						className="text-foreground text-xs font-medium"
						exit={{ opacity: 0, y: reduceMotion ? 0 : -3 }}
						initial={{ opacity: 0, y: reduceMotion ? 0 : -3 }}
					>
						Amending replaces the current commit and changes its hash.
					</motion.p>
				) : null}
			</AnimatePresence>
			<div className="flex items-center justify-between gap-3 rounded-md border bg-background px-3 py-2">
				<span className="grid flex-1 gap-0.5">
					<span className="font-medium text-xs">Sign this commit</span>
					<span
						className="text-muted-foreground text-xs"
						id={signingDescriptionId}
					>
						Use the GPG or SSH signing key configured in Git.
					</span>
				</span>
				<Switch
					aria-describedby={signingDescriptionId}
					aria-label="Sign this commit"
					checked={isSigningCommit}
					disabled={isBusy}
					onCheckedChange={onSigningChange}
				/>
			</div>
			<div className="flex flex-wrap justify-between gap-2">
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
							className={
								isCommitting
									? "animate-pulse motion-reduce:animate-none"
									: undefined
							}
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
