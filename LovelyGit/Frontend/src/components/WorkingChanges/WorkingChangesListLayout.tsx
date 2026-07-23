import { useRef, useState } from "react";
import { GripHorizontal } from "@/components/icons/lovelyIcons";
import { useWindowPointerDrag } from "@/components/layout/useWindowPointerDrag";

export function useWorkingChangesListLayout() {
	const containerRef = useRef<HTMLDivElement>(null);
	const startPointerDrag = useWindowPointerDrag();
	const [stagedCollapsed, setStagedCollapsed] = useState(false);
	const [unstagedCollapsed, setUnstagedCollapsed] = useState(false);
	const [unstagedWeight, setUnstagedWeight] = useState(1);
	const resizeBy = (delta: number) =>
		setUnstagedWeight((value) => Math.min(1.75, Math.max(0.25, value + delta)));
	const startResize = (event: React.PointerEvent<HTMLButtonElement>) => {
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
}: {
	onPointerDown: (event: React.PointerEvent<HTMLButtonElement>) => void;
	onResizeBy: (delta: number) => void;
}) {
	return (
		<button
			aria-label="Resize staged and unstaged lists"
			className="group relative h-1.5 shrink-0 cursor-row-resize"
			onKeyDown={(event) => {
				if (event.key === "ArrowUp") onResizeBy(-0.1);
				if (event.key === "ArrowDown") onResizeBy(0.1);
			}}
			onPointerDown={onPointerDown}
			type="button"
		>
			<GripHorizontal className="absolute left-1/2 top-1/2 size-3 -translate-x-1/2 -translate-y-1/2 text-muted-foreground opacity-0 group-hover:opacity-100 group-focus-visible:opacity-100" />
		</button>
	);
}
