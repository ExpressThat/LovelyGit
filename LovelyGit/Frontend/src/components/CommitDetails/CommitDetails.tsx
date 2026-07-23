import { CommitSignatureBadge } from "@/components/CommitSignatureBadge";
import type { CommitChangedFile } from "@/generated/types";
import { formatDate, shortHash } from "../CommitGraph/utils/format";
import { CommitDetailsChangedFilesList } from "./CommitDetailsChangedFilesList";
import { CommitDetailsCopyButtons } from "./CommitDetailsCopyButtons";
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
					<div className="h-4 w-40 animate-pulse rounded bg-muted" />
					<div className="h-20 animate-pulse rounded bg-muted" />
					<div className="h-40 animate-pulse rounded bg-muted" />
				</div>
			</div>
		);
	}

	if (state.status === "error") {
		return (
			<div
				className="m-4 flex items-center justify-between gap-3 rounded-md border border-destructive/40 bg-destructive/10 p-3 text-sm text-destructive"
				role="alert"
			>
				<span>{state.message}</span>
				<button
					className="shrink-0 rounded border border-destructive/40 px-2 py-1 hover:bg-destructive/10"
					onClick={detailsState.retry}
					type="button"
				>
					Retry
				</button>
			</div>
		);
	}

	const { details } = state;
	const title = details.subject || "(no commit message)";

	return (
		<div className="space-y-3 p-3 text-left text-sm min-[1000px]:space-y-4 min-[1000px]:p-4">
			<section className="space-y-2">
				<div className="flex min-w-0 items-center gap-2 text-xs text-muted-foreground">
					<span className="font-mono">{shortHash(details.hash)}</span>
					<span>{formatDate(details.date)}</span>
					<CommitSignatureBadge kind={details.signatureKind} />
				</div>
				<h3 className="break-words text-base font-semibold leading-snug text-foreground [overflow-wrap:anywhere]">
					{title}
				</h3>
				<div className="break-words text-xs text-muted-foreground [overflow-wrap:anywhere]">
					{details.author} &lt;{details.email || "unknown"}&gt;
				</div>
				<CommitDetailsCopyButtons details={details} />
			</section>

			<CommitParentSelector
				busy={state.isRefreshing}
				onChange={onParentIndexChange}
				parents={details.parents}
				selectedIndex={parentIndex}
			/>

			{state.refreshError ? (
				<div
					className="flex items-center justify-between gap-2 rounded-md border border-destructive/40 bg-destructive/10 p-2 text-destructive text-xs"
					role="alert"
				>
					<span>{state.refreshError}</span>
					<button
						className="shrink-0 rounded border border-destructive/40 px-2 py-1 hover:bg-destructive/10"
						onClick={detailsState.retry}
						type="button"
					>
						Retry
					</button>
				</div>
			) : null}

			<CommitDetailsMessage message={details.message} />

			<CommitDetailsStats
				fileCount={details.changedFiles.length}
				hasLineStats={details.hasLineStats}
				stats={details.stats}
			/>

			<CommitDetailsRefs refs={refs} />

			<div
				aria-busy={state.isRefreshing}
				className={state.isRefreshing ? "pointer-events-none opacity-60" : ""}
			>
				<CommitDetailsChangedFilesList
					files={details.changedFiles}
					hasLineStats={details.hasLineStats}
					onOpenBlame={onOpenFileBlame}
					onOpenHistory={onOpenFileHistory}
					onSelectFile={onSelectFile}
				/>
			</div>
		</div>
	);
}
