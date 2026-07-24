import { useRef, useState } from "react";
import { GripHorizontal } from "@/components/icons/lovelyIcons";
import { useWindowPointerDrag } from "@/components/layout/useWindowPointerDrag";

// WebView2 omits a focusable hr from its accessibility tree without this role.
const webViewSeparatorRole = "separator";

export function useWorkingChangesListLayout() {
	const containerRef = useRef<HTMLDivElement>(null);
	const startPointerDrag = useWindowPointerDrag();
	const [stagedCollapsed, setStagedCollapsed] = useState(false);
	const [unstagedCollapsed, setUnstagedCollapsed] = useState(false);
	const [unstagedWeight, setUnstagedWeight] = useState(1);
	const resizeBy = (delta: number) =>
		setUnstagedWeight((value) => Math.min(1.75, Math.max(0.25, value + delta)));
	const startResize = (event: React.PointerEvent<HTMLHRElement>) => {
		const container = containerRef.current;
		if (!container) return;
		event.preventDefault();
		let lastY = event.clientY;
		const height = Math.max(1, container.getBoundingClientRect().height);
		startPointerDrag({
			onMove: (moveEvent) => {
				resizeBy(((moveEvent.clientY - lastY) / height) * 2);
				lastY = moveEvent.clientY;
			},
		});
	};
	return {
		containerRef,
		resizeBy,
		setStagedCollapsed,
		setUnstagedCollapsed,
		stagedCollapsed,
		startResize,
		unstagedCollapsed,
		unstagedWeight,
	};
}

export function WorkingChangesListSplitter({
	onPointerDown,
	onResizeBy,
	value,
}: {
	onPointerDown: (event: React.PointerEvent<HTMLHRElement>) => void;
	onResizeBy: (delta: number) => void;
	value: number;
}) {
	const unstagedPercent = Math.round((value / 2) * 100);
	return (
		<div className="group relative -my-[8px] h-[24px] shrink-0">
			<hr
				aria-label="Resize staged and unstaged lists"
				aria-orientation="horizontal"
				aria-valuemax={88}
				aria-valuemin={13}
				aria-valuenow={unstagedPercent}
				aria-valuetext={`${unstagedPercent}% unstaged, ${100 - unstagedPercent}% staged`}
				className="absolute inset-0 m-0 h-full w-full cursor-row-resize border-0 bg-transparent focus-visible:outline-none"
				onKeyDown={(event) => {
					if (event.key !== "ArrowUp" && event.key !== "ArrowDown") return;
					event.preventDefault();
					onResizeBy(event.key === "ArrowUp" ? -0.1 : 0.1);
				}}
				onPointerDown={onPointerDown}
				role={webViewSeparatorRole}
				tabIndex={0}
			/>
			<GripHorizontal className="pointer-events-none absolute left-1/2 top-1/2 box-content size-[12px] -translate-x-1/2 -translate-y-1/2 rounded-sm bg-card px-1 text-muted-foreground opacity-0 ring-ring group-hover:opacity-100 group-focus-within:opacity-100 group-focus-within:ring-2" />
		</div>
	);
}
