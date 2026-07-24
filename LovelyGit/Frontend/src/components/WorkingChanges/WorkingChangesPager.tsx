import { ChevronLeft, ChevronRight } from "@/components/icons/lovelyIcons";
import { WORKING_TREE_PAGE_SIZE } from "./WorkingTreePaging";

export function WorkingChangesPager({
	isBusy,
	label,
	onPageChange,
	offset,
	pageLength,
	totalCount,
}: {
	isBusy: boolean;
	label: string;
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
	const isFirstPage = offset === 0;
	const isLastPage = end >= totalCount;
	const buttonClassName =
		"inline-flex size-6 items-center justify-center rounded hover:bg-accent hover:text-accent-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring aria-disabled:pointer-events-none aria-disabled:opacity-40 disabled:pointer-events-none disabled:opacity-40";
	const changePage = (nextOffset: number, unavailable: boolean) => {
		if (!isBusy && !unavailable) onPageChange(nextOffset);
	};
	return (
		<nav
			aria-busy={isBusy}
			aria-label={label}
			className="flex items-center gap-1 text-xs text-muted-foreground"
		>
			<span
				aria-atomic="true"
				aria-live="polite"
				className="tabular-nums"
				role="status"
			>
				{offset + 1}–{end} of {totalCount}
			</span>
			<button
				aria-disabled={isBusy || isFirstPage}
				aria-label="First file page"
				className={buttonClassName}
				disabled={isFirstPage}
				onClick={() => changePage(0, isFirstPage)}
				type="button"
			>
				<span className="flex -space-x-1">
					<ChevronLeft aria-hidden="true" size={11} />
					<ChevronLeft aria-hidden="true" size={11} />
				</span>
			</button>
			<button
				aria-disabled={isBusy || isFirstPage}
				aria-label="Previous file page"
				className={buttonClassName}
				disabled={isFirstPage}
				onClick={() =>
					changePage(Math.max(0, offset - WORKING_TREE_PAGE_SIZE), isFirstPage)
				}
				type="button"
			>
				<ChevronLeft aria-hidden="true" size={13} />
			</button>
			<button
				aria-disabled={isBusy || isLastPage}
				aria-label="Next file page"
				className={buttonClassName}
				disabled={isLastPage}
				onClick={() => changePage(offset + WORKING_TREE_PAGE_SIZE, isLastPage)}
				type="button"
			>
				<ChevronRight aria-hidden="true" size={13} />
			</button>
			<button
				aria-disabled={isBusy || isLastPage}
				aria-label="Last file page"
				className={buttonClassName}
				disabled={isLastPage}
				onClick={() => changePage(lastOffset, isLastPage)}
				type="button"
			>
				<span className="flex -space-x-1">
					<ChevronRight aria-hidden="true" size={11} />
					<ChevronRight aria-hidden="true" size={11} />
				</span>
			</button>
		</nav>
	);
}
