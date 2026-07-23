import { GripVertical } from "@/components/icons/lovelyIcons";
import { horizontalPanelHandleClassName } from "./workspaceLayering";

export function HorizontalPanelHandle({
	label,
	onPointerDown,
	onResizeBy,
	side,
}: {
	label: string;
	onPointerDown: (event: React.PointerEvent<HTMLButtonElement>) => void;
	onResizeBy: (amount: number) => void;
	side: "left" | "right";
}) {
	return (
		<button
			aria-keyshortcuts="ArrowLeft ArrowRight"
			aria-label={label}
			className={`${side === "left" ? "-left-[16px]" : "-right-[16px]"} ${horizontalPanelHandleClassName}`}
			onKeyDown={(event) => {
				if (event.key === "ArrowLeft") {
					event.preventDefault();
					onResizeBy(-16);
				}
				if (event.key === "ArrowRight") {
					event.preventDefault();
					onResizeBy(16);
				}
			}}
			onPointerDown={onPointerDown}
			title={`${label}. Use Left and Right Arrow keys to resize.`}
			type="button"
		>
			<span className="absolute inset-y-0 left-1/2 w-px -translate-x-1/2 bg-border" />
			<GripVertical className="absolute left-1/2 top-1/2 size-[20px] -translate-x-1/2 -translate-y-1/2 rounded-md border bg-sidebar p-0.5 text-muted-foreground opacity-0 shadow-sm transition-opacity group-hover:opacity-100 group-focus-visible:opacity-100 group-focus-visible:ring-2 group-focus-visible:ring-ring group-focus-visible:ring-offset-2 group-focus-visible:ring-offset-background" />
		</button>
	);
}
