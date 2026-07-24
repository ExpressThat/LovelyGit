export const horizontalPanelHandleClassName =
	"group absolute inset-y-0 z-20 w-[32px] cursor-col-resize focus-visible:outline-none";

export const workspaceDrillInLayerClassName =
	"absolute inset-0 z-30 min-w-0 overflow-hidden bg-background";

export const commitDetailsDrillInMotion = {
	animate: { x: 0, scale: 1 },
	exit: { x: 56, scale: 0.995 },
	initial: { x: 56, scale: 0.995 },
} as const;
