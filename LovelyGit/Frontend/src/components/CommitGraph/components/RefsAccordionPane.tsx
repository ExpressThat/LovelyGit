import type { ReactNode } from "react";
import {
	ChevronDown,
	ChevronRight,
	GripHorizontal,
	Plus,
} from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";

export function RefsAccordionPane({
	children,
	count,
	id,
	isOpen,
	onCreateWorktree,
	onToggle,
	weight,
}: {
	children: ReactNode;
	count: ReactNode;
	id: string;
	isOpen: boolean;
	onCreateWorktree?: () => void;
	onToggle: () => void;
	weight: number;
}) {
	return (
		<section
			className="flex min-h-0 flex-col overflow-hidden"
			data-refs-pane={id}
			style={
				isOpen ? { flexBasis: 0, flexGrow: weight, minHeight: 72 } : undefined
			}
		>
			<header className="flex h-7 shrink-0 items-center gap-1 border-b px-1 text-[10px] font-semibold uppercase text-muted-foreground">
				<button
					aria-expanded={isOpen}
					className="flex min-w-0 flex-1 items-center gap-1 rounded-md text-left focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
					onClick={onToggle}
					type="button"
				>
					{isOpen ? (
						<ChevronDown aria-hidden="true" className="size-5 p-1" />
					) : (
						<ChevronRight aria-hidden="true" className="size-5 p-1" />
					)}
					<span className="truncate">{id}</span>
				</button>
				<span>{count}</span>
				{onCreateWorktree ? (
					<Button
						aria-label="Create worktree"
						className="size-5"
						onClick={onCreateWorktree}
						size="icon-xs"
						variant="ghost"
					>
						<Plus aria-hidden="true" />
					</Button>
				) : null}
			</header>
			{isOpen ? (
				<div className="min-h-0 flex-1 overflow-hidden p-2">{children}</div>
			) : null}
		</section>
	);
}

export function RefsPaneSplitter({
	label,
	onPointerDown,
	onResizeBy,
}: {
	label: string;
	onPointerDown: (event: React.PointerEvent<HTMLButtonElement>) => void;
	onResizeBy: (amount: number) => void;
}) {
	return (
		<button
			aria-label={label}
			className="group relative z-10 h-1.5 shrink-0 cursor-row-resize border-y border-transparent hover:border-primary/50 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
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
