import type { KeyboardEvent, RefObject } from "react";

const KEYBOARD_STEP = 48;

export function CommitGraphHorizontalScrollbar({
	contentWidth,
	onScrollLeftChange,
	scrollerRef,
	scrollLeft,
	templateColumns,
	viewportWidth,
}: {
	contentWidth: number;
	onScrollLeftChange: (scrollLeft: number) => void;
	scrollerRef: RefObject<HTMLDivElement | null>;
	scrollLeft: number;
	templateColumns: string;
	viewportWidth: number;
}) {
	const maximum = Math.max(0, contentWidth - viewportWidth);
	const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
		const next = keyboardScrollLeft(
			event.key,
			scrollLeft,
			maximum,
			viewportWidth,
		);
		if (next === null || next === scrollLeft) return;
		event.preventDefault();
		if (scrollerRef.current) scrollerRef.current.scrollLeft = next;
		onScrollLeftChange(next);
	};
	return (
		<div
			className="grid h-3 border-t bg-background"
			style={{ gridTemplateColumns: templateColumns }}
		>
			<div />
			<div
				aria-controls="commit-graph-history"
				aria-disabled={maximum === 0}
				aria-label="Scroll commit graph lanes horizontally"
				aria-orientation="horizontal"
				aria-valuemax={Math.round(maximum)}
				aria-valuemin={0}
				aria-valuenow={Math.round(Math.min(scrollLeft, maximum))}
				aria-valuetext={`${Math.round(Math.min(scrollLeft, maximum))} of ${Math.round(maximum)} pixels`}
				className="custom-scrollbar overflow-x-auto overflow-y-hidden focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-inset focus-visible:ring-ring"
				ref={scrollerRef}
				onKeyDown={handleKeyDown}
				onScroll={(event) => onScrollLeftChange(event.currentTarget.scrollLeft)}
				role="scrollbar"
				tabIndex={maximum > 0 ? 0 : -1}
			>
				<div style={{ height: 1, width: contentWidth }} />
			</div>
			<div />
			<div />
			<div />
		</div>
	);
}

function keyboardScrollLeft(
	key: string,
	current: number,
	maximum: number,
	viewportWidth: number,
) {
	const page = Math.max(KEYBOARD_STEP, Math.round(viewportWidth * 0.8));
	switch (key) {
		case "ArrowLeft":
			return Math.max(0, current - KEYBOARD_STEP);
		case "ArrowRight":
			return Math.min(maximum, current + KEYBOARD_STEP);
		case "Home":
			return 0;
		case "End":
			return maximum;
		case "PageUp":
			return Math.max(0, current - page);
		case "PageDown":
			return Math.min(maximum, current + page);
		default:
			return null;
	}
}
