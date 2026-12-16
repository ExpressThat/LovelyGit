import {
	AlertTriangle,
	Box,
	File,
	FileArchive,
	FileDiff,
	Link2,
	SquareTerminal,
} from "@/components/icons/lovelyIcons";
import type {
	CommitFileDiffLine,
	CommitFileDiffResponse,
} from "@/generated/types";
import { CombinedDiff } from "./CombinedDiff";
import { CompactDiffContent } from "./CompactDiffContent";
import { hasCompactLinePayload } from "./compactLinePayload";
import { buildDiffHunkLookupIfActionable } from "./DiffHunkActions";
import { DiffMessageState } from "./DiffMessageState";
import { type DiffDisplayRow, getContextualDiffRows } from "./DiffRows";
import { SideBySideDiff } from "./SideBySideDiff";
import { VirtualTextDiff } from "./VirtualTextDiff";
import { hasVirtualTextPayload } from "./virtualTextPayload";

const LOADING_DIFF_ROWS = Array.from({ length: 16 }, (_, index) => ({
	id: `loading-diff-row-${index}`,
	width: index % 3 === 0 ? 72 : 96,
}));

export function LoadingDiff() {
	return (
		<div aria-label="Loading file diff" className="space-y-2 p-4" role="status">
			{LOADING_DIFF_ROWS.map((row) => (
				<div
					className="h-5 rounded bg-muted motion-safe:animate-pulse"
					key={row.id}
					style={{ width: `${row.width}%` }}
				/>
			))}
		</div>
	);
}

export function DiffContent({
	diff,
	contextLines,
	isLineActionBusy = false,
	lineDisplayMode,
	onStageLine,
	onStageHunk,
	onUnstageLine,
	onUnstageHunk,
	wrapLines,
}: {
	contextLines: number;
	diff: CommitFileDiffResponse;
	isLineActionBusy?: boolean;
	lineDisplayMode: "Changes" | "FullFile";
	onStageLine?: (line: CommitFileDiffLine) => void;
	onStageHunk?: (lines: CommitFileDiffLine[]) => void;
	onUnstageLine?: (line: CommitFileDiffLine) => void;
	onUnstageHunk?: (lines: CommitFileDiffLine[]) => void;
	wrapLines: boolean;
}) {
	if (diff.isTruncated) {
		return (
			<DiffMessageState
				icon={<AlertTriangle aria-hidden="true" className="size-4" />}
				title="Diff too large to display"
			>
				{diff.truncationMessage ||
					"LovelyGit skipped rendering this file to keep the interface responsive."}
			</DiffMessageState>
		);
	}

	if (diff.status === "SubmoduleChanged") {
		return (
			<DiffMessageState
				icon={<Box aria-hidden="true" className="size-4" />}
				title="Submodule entry changed."
			>
				Git recorded a different object type or commit for this path. The nested
				repository contents are not a binary file preview.
			</DiffMessageState>
		);
	}

	if (diff.isBinary) {
		return (
			<DiffMessageState
				icon={<FileArchive aria-hidden="true" className="size-4" />}
				title="Binary file diff is not available."
			>
				The file changed, but its binary contents cannot be rendered as text.
			</DiffMessageState>
		);
	}

	if (diff.status === "ModeChanged" && !diff.hasDifferences) {
		return (
			<DiffMessageState
				icon={<SquareTerminal aria-hidden="true" className="size-4" />}
				title="File mode changed."
			>
				The file contents are unchanged; Git metadata such as its executable bit
				changed.
			</DiffMessageState>
		);
	}

	if (diff.status === "SymlinkChanged" && !diff.hasDifferences) {
		return (
			<DiffMessageState
				icon={<Link2 aria-hidden="true" className="size-4" />}
				title="Symbolic link changed."
			>
				The link type or target metadata changed without a renderable text edit.
			</DiffMessageState>
		);
	}

	if (diff.status === "Renamed" && !diff.hasDifferences) {
		return (
			<DiffMessageState
				icon={<File aria-hidden="true" className="size-4" />}
				title="File contents are unchanged; only the path changed."
			>
				There are no text edits to review for this rename.
			</DiffMessageState>
		);
	}

	if (hasVirtualTextPayload(diff)) {
		return <VirtualTextDiff diff={diff} wrapLines={wrapLines} />;
	}

	if (hasCompactLinePayload(diff)) {
		return (
			<CompactDiffContent
				{...{
					contextLines,
					diff,
					isLineActionBusy,
					lineDisplayMode,
					onStageLine,
					onStageHunk,
					onUnstageLine,
					onUnstageHunk,
					wrapLines,
				}}
			/>
		);
	}

	if (diff.lines.length === 0 || !diff.hasDifferences) {
		return (
			<DiffMessageState
				icon={<FileDiff aria-hidden="true" className="size-4" />}
				title="No textual differences."
			>
				This comparison does not contain renderable text changes.
			</DiffMessageState>
		);
	}

	const lines =
		lineDisplayMode === "FullFile"
			? diff.lines.map((line): DiffDisplayRow => ({ kind: "line", line }))
			: getContextualDiffRows(diff.lines, contextLines);
	const hunkLookup = buildDiffHunkLookupIfActionable(
		diff.lines,
		contextLines,
		Boolean(onStageHunk || onUnstageHunk),
	);

	return diff.viewMode === "SideBySide" ? (
		<SideBySideDiff
			hunkLookup={hunkLookup}
			isLineActionBusy={isLineActionBusy}
			lines={lines}
			onStageLine={onStageLine}
			onStageHunk={onStageHunk}
			onUnstageLine={onUnstageLine}
			onUnstageHunk={onUnstageHunk}
			wrapLines={wrapLines}
		/>
	) : (
		<CombinedDiff
			hunkLookup={hunkLookup}
			isLineActionBusy={isLineActionBusy}
			lines={lines}
			onStageLine={onStageLine}
			onStageHunk={onStageHunk}
			onUnstageLine={onUnstageLine}
			onUnstageHunk={onUnstageHunk}
			wrapLines={wrapLines}
		/>
	);
}
