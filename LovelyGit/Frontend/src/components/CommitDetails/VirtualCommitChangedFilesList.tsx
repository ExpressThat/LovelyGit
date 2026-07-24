import { useVirtualizer } from "@tanstack/react-virtual";
import type { KeyboardEvent } from "react";
import { useRef } from "react";
import type { CommitChangedFile } from "@/generated/types";
import { CommitChangedFileRow, changedFileKey } from "./CommitChangedFileRow";
import {
	CHANGED_FILE_ROW_HEIGHT,
	getChangedFileListHeight,
	MAX_VISIBLE_CHANGED_FILES,
} from "./commitChangedFilesLayout";

type Props = {
	files: CommitChangedFile[];
	hasLineStats: boolean;
	onOpenBlame: (file: CommitChangedFile) => void;
	onOpenHistory: (file: CommitChangedFile) => void;
	onSelectFile: (file: CommitChangedFile) => void;
};

export function VirtualCommitChangedFilesList(props: Props) {
	const parentRef = useRef<HTMLElement>(null);
	const virtualizer = useVirtualizer({
		count: props.files.length,
		estimateSize: () => CHANGED_FILE_ROW_HEIGHT,
		getScrollElement: () => parentRef.current,
		overscan: 4,
	});
	const measuredRows = virtualizer.getVirtualItems();
	const virtualRows =
		measuredRows.length > 0
			? measuredRows
			: Array.from(
					{
						length: Math.min(MAX_VISIBLE_CHANGED_FILES, props.files.length),
					},
					(_, index) => ({
						index,
						start: index * CHANGED_FILE_ROW_HEIGHT,
					}),
				);

	function focusIndex(index: number) {
		const boundedIndex = Math.max(0, Math.min(index, props.files.length - 1));
		if (focusRenderedIndex(parentRef.current, boundedIndex)) return;

		virtualizer.scrollToIndex(boundedIndex, { align: "auto" });
		requestAnimationFrame(() => {
			if (focusRenderedIndex(parentRef.current, boundedIndex)) return;
			requestAnimationFrame(() =>
				focusRenderedIndex(parentRef.current, boundedIndex),
			);
		});
	}

	function handleKeyDown(event: KeyboardEvent<HTMLElement>) {
		if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey)
			return;

		const focusedRow = (event.target as Element).closest<HTMLElement>(
			"[data-changed-file-index]",
		);
		const currentIndex = focusedRow
			? Number(focusedRow.dataset.changedFileIndex)
			: Math.floor(event.currentTarget.scrollTop / CHANGED_FILE_ROW_HEIGHT);
		const pageSize = MAX_VISIBLE_CHANGED_FILES;
		let nextIndex: number;
		switch (event.key) {
			case "ArrowDown":
				nextIndex = focusedRow ? currentIndex + 1 : currentIndex;
				break;
			case "ArrowUp":
				nextIndex = focusedRow ? currentIndex - 1 : currentIndex;
				break;
			case "PageDown":
				nextIndex = currentIndex + pageSize;
				break;
			case "PageUp":
				nextIndex = currentIndex - pageSize;
				break;
			case "Home":
				nextIndex = 0;
				break;
			case "End":
				nextIndex = props.files.length - 1;
				break;
			default:
				return;
		}

		event.preventDefault();
		focusIndex(nextIndex);
	}

	return (
		<section
			aria-keyshortcuts="ArrowDown ArrowUp PageDown PageUp Home End"
			aria-label="Changed files keyboard navigation"
			className="custom-scrollbar overflow-x-hidden overflow-y-auto outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-ring/50"
			data-changed-files-list="virtual"
			onKeyDown={handleKeyDown}
			ref={parentRef}
			// biome-ignore lint/a11y/noRedundantRoles: WebView2 exposes this named section as generic without the explicit role.
			role="region"
			style={{ height: `${getChangedFileListHeight(props.files.length)}px` }}
			// biome-ignore lint/a11y/noNoninteractiveTabindex: focus enters this virtualized collection so its unmounted rows remain keyboard-reachable.
			tabIndex={0}
		>
			<ul
				aria-label="Changed files"
				className="relative list-none p-0"
				// biome-ignore lint/a11y/noRedundantRoles: WebView2 drops implicit list semantics when list markers are removed.
				role="list"
				style={{ height: `${virtualizer.getTotalSize()}px` }}
			>
				{virtualRows.map((virtualRow) => {
					const file = props.files[virtualRow.index];
					return file ? (
						<li
							aria-posinset={virtualRow.index + 1}
							aria-setsize={props.files.length}
							className="absolute left-0 right-0"
							key={changedFileKey(file)}
							// biome-ignore lint/a11y/noRedundantRoles: WebView2 also drops implicit list-item semantics after markers are removed.
							role="listitem"
							style={{ transform: `translateY(${virtualRow.start}px)` }}
						>
							<CommitChangedFileRow
								file={file}
								hasLineStats={props.hasLineStats}
								index={virtualRow.index}
								onOpenBlame={props.onOpenBlame}
								onOpenHistory={props.onOpenHistory}
								onSelectFile={props.onSelectFile}
							/>
						</li>
					) : null;
				})}
			</ul>
		</section>
	);
}

function focusRenderedIndex(parent: HTMLElement | null, index: number) {
	const row = parent?.querySelector<HTMLElement>(
		`[data-changed-file-index="${index}"]`,
	);
	row?.focus();
	return Boolean(row);
}
