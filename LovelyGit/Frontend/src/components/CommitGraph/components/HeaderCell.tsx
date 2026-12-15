import type { ColKey } from "../constants";

export type ResizeHandlers = {
	onResizeStart: (
		key: ColKey,
		event: React.PointerEvent<HTMLButtonElement>,
	) => void;
	onResizeBy: (key: ColKey, delta: number) => void;
	onReset: () => void;
};

export function HeaderCell({
	keyName,
	label,
	onResizeStart,
	onResizeBy,
	onReset,
	showHandle,
	width,
}: ResizeHandlers & {
	keyName: ColKey;
	label: string;
	showHandle: boolean;
	width: number;
}) {
	const instructions = `${width} px. Drag or use left and right arrows to resize. Hold Shift for single pixels. Press Enter or double-click to restore automatic widths.`;
	function handleKey(event: React.KeyboardEvent) {
		const step = event.shiftKey ? 1 : 12;
		switch (event.key) {
			case "ArrowLeft":
				onResizeBy(keyName, -step);
				break;
			case "ArrowRight":
				onResizeBy(keyName, step);
				break;
			case "Home":
				onResizeBy(keyName, -Infinity);
				break;
			case "End":
				onResizeBy(keyName, Infinity);
				break;
			case "Enter":
			case " ":
				onReset();
				break;
			default:
				return;
		}
		event.preventDefault();
		event.stopPropagation();
	}

	return (
		<div className="relative overflow-hidden whitespace-nowrap border-r px-2">
			{label}
			{showHandle ? (
				<button
					aria-label={`Resize ${label} column`}
					aria-description={instructions}
					aria-keyshortcuts="ArrowLeft ArrowRight Home End Enter Space"
					title={instructions}
					className="absolute right-0 top-0 h-full w-2.5 touch-none cursor-col-resize bg-transparent hover:bg-accent focus-visible:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-ring"
					onPointerDown={(event) => onResizeStart(keyName, event)}
					onKeyDown={handleKey}
					onDoubleClick={onReset}
					onClick={(event) => {
						if (event.detail === 0) onReset();
					}}
					type="button"
				/>
			) : null}
		</div>
	);
}
