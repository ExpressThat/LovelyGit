import type { ReactNode } from "react";
import {
	FolderGit2,
	FolderOpen,
	LockKeyhole,
	LockKeyholeOpen,
	SquareTerminal,
	Trash2,
} from "@/components/icons/lovelyIcons";
import {
	ContextMenu,
	ContextMenuContent,
	ContextMenuGroup,
	ContextMenuItem,
	ContextMenuLabel,
	ContextMenuSeparator,
	ContextMenuTrigger,
} from "@/components/ui/context-menu";
import type {
	RepositoryWorktreeItem,
	WorktreeMutationAction,
} from "@/generated/types";

export function WorktreeContextMenu({
	children,
	disabled,
	onAction,
	worktree,
}: {
	children: ReactNode;
	disabled: boolean;
	onAction: (
		action: WorktreeMutationAction,
		worktree: RepositoryWorktreeItem,
	) => void;
	worktree: RepositoryWorktreeItem;
}) {
	const label = worktree.branchName ?? "Detached HEAD";
	const protectedRow = disabled || worktree.isCurrent || worktree.isMain;
	return (
		<ContextMenu>
			<ContextMenuTrigger
				onContextMenuCapture={(event) =>
					event.currentTarget
						.querySelector("button")
						?.focus({ preventScroll: true })
				}
				onContextMenu={(event) => event.stopPropagation()}
			>
				{children}
			</ContextMenuTrigger>
			<ContextMenuContent aria-label={`${label} worktree at ${worktree.path}`}>
				<ContextMenuGroup>
					<ContextMenuLabel className="grid max-w-72 gap-0.5">
						<span className="truncate font-medium">
							{worktree.isMain ? "Primary worktree · " : ""}
							{label}
						</span>
						<span
							className="truncate text-left font-mono font-normal text-[10px] text-muted-foreground"
							dir="rtl"
							title={worktree.path}
						>
							<bdi dir="ltr">{worktree.path}</bdi>
						</span>
					</ContextMenuLabel>
				</ContextMenuGroup>
				<ContextMenuSeparator />
				<ContextMenuItem
					disabled={disabled || worktree.isCurrent}
					onClick={() => onAction("Open", worktree)}
				>
					<FolderGit2 aria-hidden="true" />
					Open in LovelyGit
				</ContextMenuItem>
				<ContextMenuItem
					disabled={disabled}
					onClick={() => onAction("Reveal", worktree)}
				>
					<FolderOpen aria-hidden="true" />
					Reveal in file manager
				</ContextMenuItem>
				<ContextMenuItem
					disabled={disabled}
					onClick={() => onAction("Terminal", worktree)}
				>
					<SquareTerminal aria-hidden="true" />
					Open terminal here
				</ContextMenuItem>
				<ContextMenuSeparator />
				{worktree.isLocked ? (
					<ContextMenuItem
						disabled={protectedRow}
						onClick={() => onAction("Unlock", worktree)}
					>
						<LockKeyholeOpen aria-hidden="true" />
						Unlock worktree
					</ContextMenuItem>
				) : (
					<ContextMenuItem
						disabled={protectedRow}
						onClick={() => onAction("Lock", worktree)}
					>
						<LockKeyhole aria-hidden="true" />
						Lock worktree…
					</ContextMenuItem>
				)}
				<ContextMenuItem
					className="text-foreground focus:bg-destructive/10 focus:text-foreground"
					disabled={protectedRow || worktree.isLocked}
					onClick={() => onAction("Remove", worktree)}
				>
					<Trash2 aria-hidden="true" className="text-destructive" />
					Remove worktree…
				</ContextMenuItem>
			</ContextMenuContent>
		</ContextMenu>
	);
}
