import { useEffect, useRef, useState } from "react";
import { LoaderCircle, X } from "@/components/icons/lovelyIcons";
import { RemoveRepositoryDialog } from "@/components/RemoveRepositoryDialog";
import type { KnownGitRepository } from "@/generated/types";
import { type CommitDraft, useRepositoryCloseStatus } from "@/lib/commitDrafts";
import { motion, useReducedMotion } from "@/lib/motion";
import { cn, getPathTail } from "@/lib/utils";

type RepositoryTabProps = {
	closeRepository: (
		repositoryId: string,
		confirmed?: CommitDraft,
	) => Promise<void>;
	currentRepositoryId: string | null;
	isLoadingRepositories: boolean;
	repository: KnownGitRepository;
	setCurrentRepositoryId: (repositoryId: string) => void;
	onError: (message: string | null) => void;
};

export function RepositoryTab({
	closeRepository,
	currentRepositoryId,
	isLoadingRepositories,
	repository,
	setCurrentRepositoryId,
	onError,
}: RepositoryTabProps) {
	const isActive = currentRepositoryId === repository.id;
	const label = repository.name || getPathTail(repository.path ?? "") || "Repo";
	const status = useRepositoryCloseStatus(repository.id);
	const busy = status === "closing" || status === "committing";
	const [confirming, setConfirming] = useState(false);
	const [dialog, setDialog] = useState(false);
	const close = useRef<HTMLButtonElement>(null);
	const tabRef = useRef<HTMLDivElement>(null);
	const reduced = useReducedMotion();
	const sure = confirming && status === "empty";
	useEffect(() => {
		if (isActive) {
			tabRef.current?.scrollIntoView?.({
				behavior: "auto",
				block: "nearest",
				inline: "nearest",
			});
		}
	}, [isActive]);

	async function requestClose() {
		onError(null);
		if (status === "draft") {
			setConfirming(false);
			setDialog(true);
			return;
		}
		if (!sure) {
			setConfirming(true);
			return;
		}
		setConfirming(false);
		try {
			await closeRepository(repository.id);
		} catch (failure) {
			onError(
				failure instanceof Error && failure.message
					? failure.message
					: "Could not close the repository.",
			);
		}
	}

	const action =
		status === "committing"
			? `Committing in ${label}`
			: status === "closing"
				? `Closing ${label} tab`
				: sure
					? `Sure? Close ${label} tab`
					: `Close ${label} tab`;

	return (
		<div
			data-repository-tab
			className={cn(
				"relative -mb-px inline-flex h-8 max-w-48 shrink-0 items-center rounded-t-md border pr-1 text-xs font-semibold transition-colors motion-reduce:transition-none",
				isActive
					? "z-10 border-border border-b-background bg-background text-foreground"
					: "border-transparent text-muted-foreground hover:border-border/70 hover:bg-accent/60 hover:text-accent-foreground",
				isLoadingRepositories && "opacity-60",
			)}
			ref={tabRef}
		>
			<button
				aria-current={isActive ? "page" : undefined}
				disabled={isLoadingRepositories || status === "closing"}
				className="h-full min-w-0 flex-1 truncate rounded-t-md pr-1 pl-2.5 text-left focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-ring"
				onClick={() => setCurrentRepositoryId(repository.id)}
				title={repository.path || label}
				type="button"
			>
				{label}
			</button>
			<motion.button
				animate={{ width: sure ? 46 : 24 }}
				transition={
					reduced
						? { duration: 0 }
						: { type: "spring", stiffness: 340, damping: 28 }
				}
				aria-label={action}
				title={action}
				disabled={busy || isLoadingRepositories}
				className={cn(
					"inline-flex h-6 shrink-0 items-center justify-center rounded focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-ring",
					sure
						? "bg-destructive/15 text-[11px] text-foreground hover:bg-destructive/20"
						: "text-muted-foreground hover:bg-accent hover:text-foreground",
				)}
				onMouseLeave={() => setConfirming(false)}
				onBlur={() => setConfirming(false)}
				onKeyDown={(event) => {
					if (event.key === "Escape" && sure) {
						event.stopPropagation();
						setConfirming(false);
					}
					if (event.repeat && (event.key === "Enter" || event.key === " "))
						event.preventDefault();
				}}
				onClick={() => void requestClose()}
				ref={close}
				type="button"
			>
				{busy ? (
					<LoaderCircle
						aria-hidden="true"
						className="size-3.5 motion-safe:animate-spin"
					/>
				) : sure ? (
					"Sure?"
				) : (
					<X aria-hidden="true" className="size-3.5" />
				)}
			</motion.button>
			{dialog && (
				<RemoveRepositoryDialog
					repository={repository}
					onRemove={(confirmed) => closeRepository(repository.id, confirmed)}
					returnFocus={close}
					onClose={() => setDialog(false)}
				/>
			)}
		</div>
	);
}
