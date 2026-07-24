import { useLayoutEffect, useRef } from "react";
import { CommitSignatureBadge } from "@/components/CommitSignatureBadge";
import type { CommitChangedFile } from "@/generated/types";
import {
	gitTextForAccessibleName,
	gitTextForDisplay,
} from "@/lib/gitTextDisplay";
import { formatDate, shortHash } from "../CommitGraph/utils/format";
import { CommitDetailsChangedFilesList } from "./CommitDetailsChangedFilesList";
import { CommitDetailsCopyButtons } from "./CommitDetailsCopyButtons";
import { CommitDetailsError } from "./CommitDetailsError";
import { CommitDetailsMessage } from "./CommitDetailsMessage";
import { CommitDetailsRefs } from "./CommitDetailsRefs";
import { CommitDetailsStats } from "./CommitDetailsStats";
import { CommitParentSelector } from "./CommitParentSelector";
import { useCommitDetails } from "./useCommitDetails";
import { useCommitDetailsRefs } from "./useCommitDetailsRefs";

export function CommitDetails({
	commitHash,
	onOpenFileBlame,
	onOpenFileHistory,
	onParentIndexChange,
	onSelectFile,
	parentIndex,
	repositoryId,
	refreshToken = 0,
}: {
	commitHash: string;
	onOpenFileBlame: (file: CommitChangedFile) => void;
	onOpenFileHistory: (file: CommitChangedFile) => void;
	onParentIndexChange: (parentIndex: number) => void;
	onSelectFile: (file: CommitChangedFile) => void;
	parentIndex: number;
	repositoryId: string;
	refreshToken?: number;
}) {
	const detailsState = useCommitDetails(
		repositoryId,
		commitHash,
		parentIndex,
		refreshToken,
	);
	const { state } = detailsState;
	const refs = useCommitDetailsRefs(repositoryId, commitHash);
	const loadedHeadingRef = useRef<HTMLHeadingElement>(null);
	const retryButtonRef = useRef<HTMLButtonElement>(null);
	const retryFocusPendingRef = useRef(false);
	useLayoutEffect(() => {
		if (!retryFocusPendingRef.current || state.status === "loading") return;
		if (state.status === "error" || state.refreshError) {
			retryButtonRef.current?.focus();
		} else if (!state.isRefreshing) {
			loadedHeadingRef.current?.focus();
		}
		if (state.status === "error" || !state.isRefreshing) {
			retryFocusPendingRef.current = false;
		}
	}, [state]);
	const retry = () => {
		retryFocusPendingRef.current = true;
		detailsState.retry();
	};

	if (state.status === "loading") {
		return (
			<div
				aria-label="Loading commit details"
				aria-live="polite"
				className="space-y-3 p-4"
				role="status"
			>
				<span className="sr-only">Loading commit details</span>
				<div aria-hidden="true" className="space-y-3">
					<div className="commit-details-loading-skeleton h-4 w-40 animate-pulse rounded bg-muted" />
					<div className="commit-details-loading-skeleton h-20 animate-pulse rounded bg-muted" />
					<div className="commit-details-loading-skeleton h-40 animate-pulse rounded bg-muted" />
				</div>
			</div>
		);
	}

	if (state.status === "error") {
		return (
			<CommitDetailsError
				className="m-3 min-[1000px]:m-4"
				message={state.message}
				onRetry={retry}
				retryButtonRef={retryButtonRef}
				title="Couldn’t load commit details"
			/>
		);
	}

	const { details } = state;
	const rawTitle = details.subject || "(no commit message)";
	const title = gitTextForDisplay(rawTitle);
	const accessibleTitle = gitTextForAccessibleName(rawTitle);
	const author = gitTextForDisplay(details.author);
	const email = gitTextForDisplay(details.email || "unknown");
	const accessibleAuthor = gitTextForAccessibleName(details.author);
	const accessibleEmail = gitTextForAccessibleName(details.email || "unknown");

	return (
		<div className="space-y-3 p-3 text-left text-sm min-[1000px]:space-y-4 min-[1000px]:p-4">
			<section className="space-y-2">
				<div className="flex min-w-0 items-center gap-2 text-xs text-muted-foreground">
					<span className="font-mono">{shortHash(details.hash)}</span>
					<span>{formatDate(details.date)}</span>
					<CommitSignatureBadge kind={details.signatureKind} />
				</div>
				<h3
					aria-label={accessibleTitle}
					className="break-words text-base font-semibold leading-snug text-foreground outline-none [overflow-wrap:anywhere]"
					ref={loadedHeadingRef}
					tabIndex={-1}
				>
					{title}
				</h3>
				{/* A fieldset would misrepresent read-only commit metadata. */}
				{/* biome-ignore lint/a11y/useSemanticElements: this named group exposes both visual fields as one announcement. */}
				<div
					aria-label={`Author: ${accessibleAuthor}, email: ${accessibleEmail}`}
					className="break-words text-xs text-muted-foreground [overflow-wrap:anywhere]"
					role="group"
				>
					<span aria-hidden="true">
						{author} &lt;{email}&gt;
					</span>
				</div>
				<CommitDetailsCopyButtons details={details} />
			</section>

			<CommitParentSelector
				busy={state.isRefreshing}
				onChange={onParentIndexChange}
				parents={details.parents}
				selectedIndex={state.comparisonParentIndex}
			/>

			{state.refreshError ? (
				<CommitDetailsError
					message={state.refreshError}
					onRetry={retry}
					retryButtonRef={retryButtonRef}
					title="Couldn’t refresh commit details"
				/>
			) : null}

			<CommitDetailsMessage message={details.message} />

			<CommitDetailsStats
				fileCount={details.changedFiles.length}
				hasLineStats={details.hasLineStats}
				stats={details.stats}
			/>

			<CommitDetailsRefs key={commitHash} refs={refs} />

			<div
				aria-busy={state.isRefreshing}
				className={state.isRefreshing ? "pointer-events-none opacity-60" : ""}
			>
				<CommitDetailsChangedFilesList
					files={details.changedFiles}
					hasLineStats={details.hasLineStats}
					key={`${details.hash}:${state.comparisonParentIndex}`}
					onOpenBlame={onOpenFileBlame}
					onOpenHistory={onOpenFileHistory}
					onSelectFile={onSelectFile}
				/>
			</div>
		</div>
	);
}
