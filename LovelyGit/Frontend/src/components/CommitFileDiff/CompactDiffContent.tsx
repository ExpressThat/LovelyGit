import { useEffect, useState } from "react";
import type {
	CommitFileDiffLine,
	CommitFileDiffResponse,
} from "@/generated/types";
import { CombinedDiff } from "./CombinedDiff";
import { loadCompactLines, releaseCompactLines } from "./compactLinePayload";
import { buildDiffHunkLookupIfActionable } from "./DiffHunkActions";
import { type DiffDisplayRow, getContextualDiffRows } from "./DiffRows";
import { SideBySideDiff } from "./SideBySideDiff";

const COMPACT_LOADING_ROWS = Array.from({ length: 12 }, (_, index) => ({
	id: `compact-diff-loading-${index}`,
	width: index % 3 === 0 ? 72 : 96,
}));

export function CompactDiffContent({
	contextLines,
	diff,
	isLineActionBusy,
	lineDisplayMode,
	onStageLine,
	onStageHunk,
	onUnstageLine,
	onUnstageHunk,
	wrapLines,
}: {
	contextLines: number;
	diff: CommitFileDiffResponse;
	isLineActionBusy: boolean;
	lineDisplayMode: "Changes" | "FullFile";
	onStageLine?: (line: CommitFileDiffLine) => void;
	onStageHunk?: (lines: CommitFileDiffLine[]) => void;
	onUnstageLine?: (line: CommitFileDiffLine) => void;
	onUnstageHunk?: (lines: CommitFileDiffLine[]) => void;
	wrapLines: boolean;
}) {
	const [decoded, setDecoded] = useState<
		| { source: CommitFileDiffResponse; lines: CommitFileDiffLine[] }
		| { source: CommitFileDiffResponse; error: string }
		| null
	>(null);
	useEffect(() => {
		let active = true;
		loadCompactLines(diff)
			.then((loadedLines) => {
				if (active) {
					setDecoded({ source: diff, lines: loadedLines });
				}
			})
			.catch((loadError: unknown) => {
				if (active) {
					setDecoded({
						source: diff,
						error:
							loadError instanceof Error
								? loadError.message
								: "Failed to load compact diff.",
					});
				}
			});
		return () => {
			active = false;
			releaseCompactLines(diff);
		};
	}, [diff]);

	if (decoded?.source !== diff) return <CompactDiffLoading />;
	if ("error" in decoded)
		return (
			<div
				role="alert"
				data-diff-next=""
				tabIndex={-1}
				className="m-4 rounded-md border p-3 text-sm"
			>
				{decoded.error}
			</div>
		);
	const { lines } = decoded;
	if (lines.length === 0 || !lines.some(isChangedLine)) {
		return (
			<div className="m-4 rounded-md border bg-card p-4 text-sm text-muted-foreground">
				No textual differences.
			</div>
		);
	}

	const rows =
		lineDisplayMode === "FullFile"
			? lines.map((line): DiffDisplayRow => ({ kind: "line", line }))
			: getContextualDiffRows(lines, contextLines);
	const hunkLookup = buildDiffHunkLookupIfActionable(
		lines,
		contextLines,
		Boolean(onStageHunk || onUnstageHunk),
	);

	return diff.viewMode === "SideBySide" ? (
		<SideBySideDiff
			hunkLookup={hunkLookup}
			{...{
				isLineActionBusy,
				onStageLine,
				onStageHunk,
				onUnstageLine,
				onUnstageHunk,
				wrapLines,
			}}
			lines={rows}
		/>
	) : (
		<CombinedDiff
			hunkLookup={hunkLookup}
			{...{
				isLineActionBusy,
				onStageLine,
				onStageHunk,
				onUnstageLine,
				onUnstageHunk,
				wrapLines,
			}}
			lines={rows}
		/>
	);
}

function isChangedLine(line: CommitFileDiffLine) {
	return (
		line.changeType === "Added" ||
		line.changeType === "Deleted" ||
		line.changeType === "Inserted" ||
		line.changeType === "Modified"
	);
}

function CompactDiffLoading() {
	return (
		<div className="space-y-2 p-4">
			{COMPACT_LOADING_ROWS.map((row) => (
				<div
					className="h-5 animate-pulse rounded bg-muted"
					key={row.id}
					style={{ width: `${row.width}%` }}
				/>
			))}
		</div>
	);
}
