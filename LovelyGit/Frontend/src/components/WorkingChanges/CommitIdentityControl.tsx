import { useRef, useState } from "react";
import {
	AlertTriangle,
	LoaderCircle,
	Pencil,
	UserRound,
} from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import type {
	GitCommitIdentity,
	GitIdentityValueSource,
} from "@/generated/types";
import { motion, useReducedMotion } from "@/lib/motion";
import { DeferredCommitIdentityDialog } from "./DeferredCommitIdentityDialog";
import { useCommitIdentity } from "./useCommitIdentity";

export function CommitIdentityControl({
	disabled,
	repositoryId,
}: {
	disabled: boolean;
	repositoryId: string;
}) {
	const identity = useCommitIdentity(repositoryId);
	const [editor, setEditor] = useState<typeof identity.visit | null>(null);
	const trigger = useRef<HTMLButtonElement>(null);
	const [focused, setFocused] = useState(false);
	const open = editor === identity.visit;
	function toggle(next: boolean) {
		identity.clearFailure();
		setEditor(next ? identity.visit : null);
	}
	const reduceMotion = useReducedMotion();
	const summaryTitle = identityTitle(
		identity.identity,
		identity.error,
		identity.isLoading,
	);
	const summarySubtitle = identitySubtitle(
		identity.identity,
		identity.error,
		identity.isLoading,
	);
	return (
		<>
			<div className="flex min-w-0 items-center gap-2 rounded-md border bg-background px-3 py-2">
				<div className="grid size-8 shrink-0 place-items-center rounded-full bg-primary/10 text-primary">
					{identity.isLoading ? (
						<LoaderCircle
							aria-label="Loading commit identity"
							className="motion-safe:animate-spin"
							size={15}
						/>
					) : identity.identity?.isComplete ? (
						<UserRound aria-hidden="true" size={15} />
					) : (
						<AlertTriangle
							aria-hidden="true"
							className="text-destructive"
							size={15}
						/>
					)}
				</div>
				<div
					role="status"
					aria-label="Commit identity"
					aria-atomic="true"
					className="min-w-0 flex-1"
					key={repositoryId}
				>
					<motion.div
						animate={{ opacity: 1, y: 0 }}
						initial={
							reduceMotion || identity.isLoading ? false : { opacity: 0, y: 2 }
						}
						key={identityKey(
							identity.identity,
							identity.error,
							identity.isLoading,
						)}
						transition={{ duration: reduceMotion ? 0 : 0.1 }}
					>
						<p className="truncate font-medium text-xs" title={summaryTitle}>
							{summaryTitle}
						</p>
						<p
							className="truncate text-muted-foreground text-xs"
							title={summarySubtitle}
						>
							{summarySubtitle}
						</p>
					</motion.div>
				</div>
				<Button
					ref={trigger}
					aria-haspopup="dialog"
					aria-label="Edit commit identity"
					className="aria-disabled:opacity-50"
					disabled={disabled || identity.isLoading || identity.isSaving}
					focusableWhenDisabled={focused}
					onFocus={() => setFocused(true)}
					onBlur={() => setFocused(false)}
					onClick={() => toggle(true)}
					size="icon-sm"
					title="Edit commit identity"
					type="button"
					variant="ghost"
				>
					<Pencil aria-hidden="true" />
				</Button>
			</div>
			{open ? (
				<DeferredCommitIdentityDialog
					error={identity.failure ?? identity.error}
					finalFocus={trigger}
					onReload={identity.load}
					onEdit={identity.clearFailure}
					isLoading={identity.isLoading}
					clearing={identity.action === "clear"}
					identity={identity.identity}
					isSaving={identity.isSaving}
					onClear={identity.clear}
					onOpenChange={toggle}
					onSave={identity.save}
					open={open}
				/>
			) : null}
		</>
	);
}

function identityTitle(
	identity: GitCommitIdentity | null,
	error: string | null,
	loading: boolean,
) {
	if (loading) return "Reading commit identity";
	if (error) return "Commit identity unavailable";
	if (!identity?.isComplete) return "Commit identity not configured";
	return `${identity.name} <${identity.email}>`;
}

function identitySubtitle(
	identity: GitCommitIdentity | null,
	error: string | null,
	loading: boolean,
) {
	if (loading) return "Checking Git settings…";
	if (error) return error;
	if (!identity?.isComplete)
		return "Add an author name and email before committing";
	return sourceLabel(identity.nameSource, identity.emailSource);
}

function sourceLabel(
	name: GitIdentityValueSource,
	email: GitIdentityValueSource,
) {
	if (name !== email) return "Mixed Git settings";
	if (name === "Worktree") return "This worktree";
	if (name === "Repository") return "This repository";
	if (name === "Environment") return "Environment override";
	return "Git defaults";
}

function identityKey(
	identity: GitCommitIdentity | null,
	error: string | null,
	loading: boolean,
) {
	return loading
		? "loading"
		: (error ?? `${identity?.name}:${identity?.email}`);
}
