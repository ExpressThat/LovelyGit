import { type RefObject, useLayoutEffect, useRef } from "react";
import {
	AlertTriangle,
	GitCommitHorizontal,
	RefreshCw,
} from "@/components/icons/lovelyIcons";
import type { useCommitGraphData } from "../hooks/useCommitGraphData";
import type { useRepositoryRefs } from "../hooks/useRepositoryRefs";

type HistoryStatus = Pick<
	ReturnType<typeof useCommitGraphData>,
	| "error"
	| "unavailableCommitHash"
	| "isInitialLoading"
	| "isRetrying"
	| "retry"
	| "totalRows"
>;

export function CommitHistoryNotice({
	history,
	references,
	historyRef,
}: {
	history: HistoryStatus;
	references?: Pick<
		ReturnType<typeof useRepositoryRefs>,
		"status" | "refresh"
	> & { message?: string };
	historyRef: RefObject<HTMLElement | null>;
}) {
	const { isInitialLoading, totalRows } = history;
	const refsError = references?.message;
	const missing = history.unavailableCommitHash;
	const showMissing = !history.error && !!missing;
	const error = history.error || missing || refsError;
	const isRetrying =
		history.isRetrying ||
		Boolean(refsError && references?.status === "loading");
	const subject =
		history.error || missing ? "commit history" : "repository references";
	const title = showMissing
		? totalRows
			? "History is incomplete"
			: "Couldn’t read commit history"
		: history.error && totalRows
			? "Couldn’t load more commits"
			: `Couldn’t load ${subject}`;
	const restoreFocus = useRef(false);
	useLayoutEffect(() => {
		if (error || !restoreFocus.current) return;
		restoreFocus.current = false;
		const container = historyRef.current;
		if (
			container &&
			container.ownerDocument.activeElement === container.ownerDocument.body
		) {
			container.focus({ preventScroll: true });
		}
	}, [error, historyRef]);

	if (!error) {
		if (isInitialLoading || totalRows) return null;
		return (
			<div
				role="status"
				className="flex items-center gap-2 border-b bg-card px-3 py-3 text-xs text-foreground"
			>
				<GitCommitHorizontal
					aria-hidden="true"
					className="size-4 shrink-0 text-muted-foreground"
				/>
				No commits yet. Your first commit will appear here.
			</div>
		);
	}

	return (
		<div className="flex max-h-[45%] shrink-0 flex-wrap items-center gap-2 overflow-y-auto border-b bg-card px-3 py-2 text-xs text-foreground">
			<AlertTriangle
				aria-hidden="true"
				className="size-4 shrink-0 text-destructive"
			/>
			<div className="min-w-0 flex-1 basis-32 [overflow-wrap:anywhere]">
				{isRetrying ? (
					<div role="status">Retrying {subject}…</div>
				) : (
					<div role="alert">
						<p className="font-semibold">{title}</p>
						<p className="text-muted-foreground">
							{showMissing ? (
								<>
									Commit <code title={missing}>{missing.slice(0, 12)}</code> is
									missing or unreadable. Retry after restoring access to the
									object.
								</>
							) : (
								error
							)}
						</p>
					</div>
				)}
			</div>
			<button
				type="button"
				aria-label={`Retry loading ${subject}`}
				aria-disabled={isRetrying}
				className="inline-flex h-8 shrink-0 items-center gap-1.5 rounded-md border bg-background px-2.5 font-medium hover:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring aria-disabled:cursor-wait"
				onClick={() => {
					if (isRetrying) return;
					restoreFocus.current = true;
					if (history.error || missing) history.retry();
					if (references?.status === "error") references.refresh();
				}}
				onBlur={(event) => {
					if (event.relatedTarget) restoreFocus.current = false;
				}}
			>
				<RefreshCw
					aria-hidden="true"
					className={
						isRetrying ? "size-3.5 motion-safe:animate-spin" : "size-3.5"
					}
				/>
				Retry
			</button>
		</div>
	);
}
