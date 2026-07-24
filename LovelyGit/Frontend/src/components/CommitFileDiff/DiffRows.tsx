import { Minus, Plus } from "@/components/icons/lovelyIcons";
import type { CommitFileDiffLine } from "@/generated/types";

export type DiffLineAction = {
	kind: "stage" | "unstage";
	onClick: (line: CommitFileDiffLine) => void;
};

export type DiffDisplayRow =
	| { kind: "line"; line: CommitFileDiffLine }
	| { kind: "separator" };

export function DiffChunkSeparator() {
	return (
		<div className="flex min-h-[18px] select-none items-center border-y border-dashed border-border bg-card/70 px-3 text-[10px] font-semibold uppercase tracking-wide text-muted-foreground">
			<span className="h-px flex-1 bg-border" />
			<span className="px-2">Hidden unchanged lines</span>
			<span className="h-px flex-1 bg-border" />
		</div>
	);
}

export function DiffLineActionButton({
	action,
	disabled = false,
	line,
}: {
	action: DiffLineAction;
	disabled?: boolean;
	line: CommitFileDiffLine;
}) {
	const Icon = action.kind === "stage" ? Plus : Minus;
	const label = getLineActionLabel(action.kind, line);
	const colorClass =
		action.kind === "stage"
			? "text-emerald-600 hover:bg-emerald-500/15 hover:text-emerald-500 dark:text-emerald-300"
			: "text-amber-600 hover:bg-amber-500/15 hover:text-amber-500 dark:text-amber-300";
	return (
		<button
			aria-label={label}
			className={`flex min-h-[18px] items-center justify-center border-l opacity-75 hover:opacity-100 disabled:pointer-events-none disabled:opacity-35 ${colorClass}`}
			disabled={disabled}
			onClick={() => action.onClick(line)}
			title={label}
			type="button"
		>
			<Icon aria-hidden="true" size={12} strokeWidth={3} />
		</button>
	);
}

export function getSideBySideLineAction(
	line: CommitFileDiffLine,
	side: "old" | "new",
	onStageLine?: (line: CommitFileDiffLine) => void,
	onUnstageLine?: (line: CommitFileDiffLine) => void,
): DiffLineAction | undefined {
	if (line.changeType === "Deleted") {
		return side === "old"
			? getAvailableLineAction(onStageLine, onUnstageLine)
			: undefined;
	}

	if (line.changeType === "Inserted" || line.changeType === "Modified") {
		return side === "new"
			? getAvailableLineAction(onStageLine, onUnstageLine)
			: undefined;
	}

	return undefined;
}

export function getCombinedLineAction(
	line: CommitFileDiffLine,
	onStageLine?: (line: CommitFileDiffLine) => void,
	onUnstageLine?: (line: CommitFileDiffLine) => void,
): DiffLineAction | undefined {
	if (
		line.changeType !== "Deleted" &&
		line.changeType !== "Inserted" &&
		line.changeType !== "Modified"
	) {
		return undefined;
	}

	return getAvailableLineAction(onStageLine, onUnstageLine);
}

export function getCombinedLineActionPayload(
	rows: DiffDisplayRow[],
	index: number,
): CommitFileDiffLine | null {
	const row = rows[index];
	if (!row || row.kind !== "line") {
		return null;
	}

	const line = row.line;
	if (line.changeType === "Deleted") {
		const next = rows[index + 1];
		if (isReplacementPair(line, next)) return null;
	}

	if (line.changeType === "Inserted") {
		const previous = rows[index - 1];
		if (
			isReplacementPair(previous?.kind === "line" ? previous.line : null, row)
		) {
			return {
				...line,
				changeType: "Modified",
				oldLineNumber:
					previous?.kind === "line" ? previous.line.oldLineNumber : null,
				oldText:
					previous?.kind === "line" ? workingLineText(previous.line) : "",
				newText: workingLineText(line),
			};
		}
	}

	return line;
}

function isReplacementPair(
	deleted: CommitFileDiffLine | null,
	inserted: DiffDisplayRow | undefined,
) {
	return (
		deleted?.changeType === "Deleted" &&
		inserted?.kind === "line" &&
		inserted.line.changeType === "Inserted" &&
		deleted.oldLineNumber != null &&
		inserted.line.newLineNumber != null
	);
}

function getAvailableLineAction(
	onStageLine?: (line: CommitFileDiffLine) => void,
	onUnstageLine?: (line: CommitFileDiffLine) => void,
): DiffLineAction | undefined {
	if (onStageLine) {
		return { kind: "stage", onClick: onStageLine };
	}

	if (onUnstageLine) {
		return { kind: "unstage", onClick: onUnstageLine };
	}

	return undefined;
}

export function getContextualDiffRows(
	lines: CommitFileDiffLine[],
	contextLines: number,
): DiffDisplayRow[] {
	if (lines.length === 0) {
		return [];
	}

	const ranges: Array<{ end: number; start: number }> = [];
	const context = Math.max(0, contextLines);
	for (let index = 0; index < lines.length; index++) {
		if (!isDiffChangedLine(lines[index])) {
			continue;
		}

		const start = Math.max(0, index - context);
		const end = Math.min(lines.length - 1, index + context);
		const previous = ranges.at(-1);
		if (previous && start <= previous.end + 1) {
			previous.end = Math.max(previous.end, end);
		} else {
			ranges.push({ end, start });
		}
	}

	if (
		ranges.length === 0 ||
		(ranges.length === 1 &&
			ranges[0].start === 0 &&
			ranges[0].end === lines.length - 1)
	) {
		return lines.map((line) => ({ kind: "line", line }));
	}

	const rows: DiffDisplayRow[] = [];
	for (let rangeIndex = 0; rangeIndex < ranges.length; rangeIndex++) {
		if (rangeIndex > 0) {
			rows.push({ kind: "separator" });
		}
		const range = ranges[rangeIndex];
		for (let index = range.start; index <= range.end; index++) {
			rows.push({ kind: "line", line: lines[index] });
		}
	}

	return rows;
}

function isDiffChangedLine(line: CommitFileDiffLine) {
	return (
		line.changeType === "Deleted" ||
		line.changeType === "Inserted" ||
		line.changeType === "Modified"
	);
}

function workingLineText(line: CommitFileDiffLine) {
	return line.text || line.newText || line.oldText || "";
}

function getLineActionLabel(
	kind: DiffLineAction["kind"],
	line: CommitFileDiffLine,
) {
	const verb = kind === "stage" ? "Stage" : "Unstage";
	const target =
		line.changeType === "Modified"
			? "replacement"
			: line.changeType === "Deleted"
				? "deletion"
				: line.changeType === "Inserted"
					? "addition"
					: "line";
	const lineNumber = line.newLineNumber ?? line.oldLineNumber;
	return lineNumber == null
		? `${verb} ${target}`
		: `${verb} ${target} at line ${lineNumber.toLocaleString()}`;
}
