import { useLayoutEffect, useRef } from "react";
import type { CommitFileSelection } from "@/AppPanelState";
import type { CommitChangedFile } from "@/generated/types";
import { CommitDetailsChangedFilesList } from "./CommitDetailsChangedFilesList";
import { CommitDetailsError } from "./CommitDetailsError";
import { CommitDetailsHeader } from "./CommitDetailsHeader";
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
	onSelectFile: (file: CommitFileSelection) => void;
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
		if (
			state.status === "error" ||
			state.refreshError ||
			state.details.hasUnavailableObjects
		) {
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

	return (
		<div className="space-y-3 p-3 text-left text-sm min-[1000px]:space-y-4 min-[1000px]:p-4">
			<CommitDetailsHeader
				details={details}
				headingRef={loadedHeadingRef}
				key={`header:${details.hash}`}
			/>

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

			{details.hasUnavailableObjects ? (
				state.isRefreshing ? (
					<p role="status">Checking file contents…</p>
				) : state.refreshError ? null : (
					<CommitDetailsError
						title="Line totals unavailable"
						message="Some Git objects could not be read. You can still open the listed files. Check the repository and retry."
						onRetry={retry}
						retryButtonRef={retryButtonRef}
					/>
				)
			) : (
				<CommitDetailsStats
					fileCount={details.changedFiles.length}
					hasLineStats={details.hasLineStats}
					stats={details.stats}
				/>
			)}

			<CommitDetailsRefs key={`refs:${commitHash}`} refs={refs} />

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
					onSelectFile={(file) =>
						onSelectFile(
							details.hasLineStats ? file : { ...file, hasLineStats: false },
						)
					}
				/>
			</div>
		</div>
	);
}
