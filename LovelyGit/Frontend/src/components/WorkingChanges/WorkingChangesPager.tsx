import { ChevronLeft, ChevronRight } from "@/components/icons/lovelyIcons";
import { WORKING_TREE_PAGE_SIZE } from "./WorkingTreePaging";

export function WorkingChangesPager({
	isBusy,
	onPageChange,
	offset,
	pageLength,
	totalCount,
}: {
	isBusy: boolean;
	onPageChange: (offset: number) => void;
	offset: number;
	pageLength: number;
	totalCount: number;
}) {
	if (totalCount <= pageLength && offset === 0) return null;
	const end = Math.min(totalCount, offset + pageLength);
	const lastOffset =
		Math.floor((totalCount - 1) / WORKING_TREE_PAGE_SIZE) *
		WORKING_TREE_PAGE_SIZE;
	return (
		<div className="flex items-center gap-1 text-xs text-muted-foreground">
			<span className="tabular-nums">
				{offset + 1}–{end} of {totalCount}
			</span>
			<button
				aria-label="First file page"
				className="inline-flex size-6 items-center justify-center rounded hover:bg-accent hover:text-accent-foreground disabled:pointer-events-none disabled:opacity-40"
				disabled={isBusy || offset === 0}
				onClick={() => onPageChange(0)}
				type="button"
			>
				<span className="flex -space-x-1">
					<ChevronLeft aria-hidden="true" size={11} />
					<ChevronLeft aria-hidden="true" size={11} />
				</span>
			</button>
			<button
				aria-label="Previous file page"
				className="inline-flex size-6 items-center justify-center rounded hover:bg-accent hover:text-accent-foreground disabled:pointer-events-none disabled:opacity-40"
				disabled={isBusy || offset === 0}
				onClick={() =>
					onPageChange(Math.max(0, offset - WORKING_TREE_PAGE_SIZE))
				}
				type="button"
			>
				<ChevronLeft aria-hidden="true" size={13} />
			</button>
			<button
				aria-label="Next file page"
				className="inline-flex size-6 items-center justify-center rounded hover:bg-accent hover:text-accent-foreground disabled:pointer-events-none disabled:opacity-40"
				disabled={isBusy || end >= totalCount}
				onClick={() => onPageChange(offset + WORKING_TREE_PAGE_SIZE)}
				type="button"
			>
				<ChevronRight aria-hidden="true" size={13} />
			</button>
			<button
				aria-label="Last file page"
				className="inline-flex size-6 items-center justify-center rounded hover:bg-accent hover:text-accent-foreground disabled:pointer-events-none disabled:opacity-40"
				disabled={isBusy || end >= totalCount}
				onClick={() => onPageChange(lastOffset)}
				type="button"
			>
				<span className="flex -space-x-1">
					<ChevronRight aria-hidden="true" size={11} />
					<ChevronRight aria-hidden="true" size={11} />
				</span>
			</button>
		</div>
	);
}
