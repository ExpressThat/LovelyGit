import { useVirtualizer } from "@tanstack/react-virtual";
import { useEffect, useLayoutEffect, useMemo, useRef, useState } from "react";
import { useWindowPointerDrag } from "@/components/layout/useWindowPointerDrag";
import type { ColKey } from "../constants";
import { OVERSCAN, ROW_HEIGHT } from "../constants";
import { laneWidth, resizePair, resolveWidths } from "../utils/columns";

export function useCommitGraphViewport({
	ensureRangeLoaded,
	isInitialLoading = true,
	laneCount,
	repositoryId,
	totalRows,
}: {
	ensureRangeLoaded: (startIndex: number, endIndex: number) => void;
	isInitialLoading?: boolean;
	laneCount: number;
	repositoryId: string | null;
	totalRows: number;
}) {
	const viewportRef = useRef<HTMLDivElement | null>(null);
	const scrollRef = useRef<HTMLElement | null>(null);
	const graphScrollerRef = useRef<HTMLDivElement | null>(null);
	const [containerWidth, setContainerWidth] = useState(0);
	const [graphScrollLeft, setGraphScrollLeft] = useState(0);
	const [preferredWidths, setPreferredWidths] = useState<Record<
		ColKey,
		number
	> | null>(null);
	const startPointerDrag = useWindowPointerDrag();

	useEffect(() => {
		const node = viewportRef.current;
		if (!node) return;

		const observer = new ResizeObserver((entries) => {
			const nextWidth = Math.floor(entries[0]?.contentRect.width ?? 0);
			setContainerWidth((current) =>
				current === nextWidth ? current : nextWidth,
			);
		});
		observer.observe(node);
		return () => observer.disconnect();
	}, []);

	const widths = useMemo(
		() => resolveWidths(containerWidth, preferredWidths, laneCount),
		[containerWidth, preferredWidths, laneCount],
	);
	const templateColumns = useMemo(
		() =>
			`${widths.branch}px ${widths.graph}px ${widths.message}px ${widths.hash}px minmax(0, 1fr)`,
		[widths],
	);
	const graphContentWidth = useMemo(
		() => Math.max(widths.graph, laneWidth(laneCount)),
		[laneCount, widths.graph],
	);

	useEffect(() => {
		const maximum = Math.max(0, graphContentWidth - widths.graph);
		if (graphScrollLeft > maximum) setGraphScrollLeft(maximum);
	}, [graphContentWidth, graphScrollLeft, widths.graph]);

	const contentHeight = commitGraphContentHeight(totalRows, isInitialLoading);
	const virtualizer = useVirtualizer({
		count: contentHeight / ROW_HEIGHT,
		estimateSize: () => ROW_HEIGHT,
		getScrollElement: () => scrollRef.current,
		overscan: OVERSCAN,
	});
	const previousRepositoryId = useRef(repositoryId);
	useLayoutEffect(() => {
		if (previousRepositoryId.current === repositoryId) return;
		previousRepositoryId.current = repositoryId;
		virtualizer.scrollToOffset(0);
		if (scrollRef.current) scrollRef.current.scrollTop = 0;
		if (viewportRef.current) viewportRef.current.scrollLeft = 0;
		if (graphScrollerRef.current) graphScrollerRef.current.scrollLeft = 0;
		setGraphScrollLeft(0);
	}, [repositoryId, virtualizer]);
	const virtualItems = virtualizer.getVirtualItems();

	useEffect(() => {
		const first = virtualItems[0];
		const last = virtualItems[virtualItems.length - 1];
		if (first && last) ensureRangeLoaded(first.index, last.index);
	}, [ensureRangeLoaded, virtualItems]);

	const handleResizeStart = (
		leftKey: ColKey,
		event: React.PointerEvent<HTMLButtonElement>,
	) => {
		if (event.button !== 0) return;
		event.preventDefault();
		const startX = event.clientX;
		startPointerDrag({
			onMove: (moveEvent) => {
				const next = resizePair(widths, leftKey, moveEvent.clientX - startX);
				setPreferredWidths(next === widths ? preferredWidths : next);
			},
			onCancel: () => setPreferredWidths(preferredWidths),
		});
	};

	return {
		contentHeight,
		graphContentWidth,
		graphScrollerRef,
		graphScrollLeft,
		graphViewportWidth: widths.graph,
		headerProps: {
			onResizeStart: handleResizeStart,
			onResizeBy: (key: ColKey, delta: number) => {
				const next = resizePair(widths, key, delta);
				if (next !== widths) setPreferredWidths(next);
			},
			onReset: () => setPreferredWidths(null),
			widths,
		},
		scrollRef,
		setGraphScrollLeft,
		templateColumns,
		virtualItems,
		viewportRef,
	};
}

export function commitGraphContentHeight(
	totalRows: number,
	isInitialLoading = true,
) {
	return (totalRows || (isInitialLoading ? 140 : 0)) * ROW_HEIGHT;
}
