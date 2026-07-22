import { useVirtualizer } from "@tanstack/react-virtual";
import { useRef } from "react";
import type { RefGroup } from "./RefCellUtils";
import { RefGroupPill, type RefGroupPillProps } from "./RefGroupPill";

const ROW_HEIGHT = 18;
const INITIAL_WINDOW = 12;
const VIRTUALIZE_AFTER = 30;

export function RefGroupHoverList({
	groups,
	...pillProps
}: RefGroupHoverListProps) {
	if (groups.length <= VIRTUALIZE_AFTER) {
		return (
			<div className="flex flex-col" data-ref-hover-list="static">
				{groups.map((group) => (
					<div className="flex h-[18px] py-0.5" key={group.key}>
						<RefGroupPill {...pillProps} group={group} wide />
					</div>
				))}
			</div>
		);
	}

	return <VirtualRefGroupList {...pillProps} groups={groups} />;
}

function VirtualRefGroupList({ groups, ...pillProps }: RefGroupHoverListProps) {
	const scrollRef = useRef<HTMLDivElement>(null);
	const virtualizer = useVirtualizer({
		count: groups.length,
		estimateSize: () => ROW_HEIGHT,
		getScrollElement: () => scrollRef.current,
		overscan: 6,
	});
	const measuredRows = virtualizer.getVirtualItems();
	const visibleRows =
		measuredRows.length > 0
			? measuredRows
			: Array.from(
					{ length: Math.min(groups.length, INITIAL_WINDOW) },
					(_, index) => ({ index, start: index * ROW_HEIGHT }),
				);
	return (
		<div
			className="custom-scrollbar overflow-x-hidden overflow-y-auto"
			data-ref-hover-list="virtual"
			ref={scrollRef}
			style={{
				height: groups.length * ROW_HEIGHT,
				maxHeight: "calc(var(--available-height) - 0.75rem)",
			}}
		>
			<div className="relative" style={{ height: virtualizer.getTotalSize() }}>
				{visibleRows.map((row) => {
					const group = groups[row.index];
					return group ? (
						<div
							className="absolute inset-x-0 flex h-[18px] py-0.5"
							key={group.key}
							style={{ transform: `translateY(${row.start}px)` }}
						>
							<RefGroupPill {...pillProps} group={group} wide />
						</div>
					) : null;
				})}
			</div>
		</div>
	);
}

type RefGroupHoverListProps = Omit<RefGroupPillProps, "group"> & {
	groups: RefGroup[];
};
