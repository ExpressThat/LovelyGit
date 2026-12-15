import { useRef, useState } from "react";
import { FolderGit2, FolderOpen, Trash2 } from "@/components/icons/lovelyIcons";
import { RemoveRepositoryDialog } from "@/components/RemoveRepositoryDialog";
import { revealKnownRepository } from "@/components/TopNavBar/components/RepositoryCommands";
import { Button } from "@/components/ui/button";
import {
	ContextMenu,
	ContextMenuContent,
	ContextMenuGroup,
	ContextMenuItem,
	ContextMenuLabel,
	ContextMenuSeparator,
	ContextMenuTrigger,
} from "@/components/ui/context-menu";
import type { KnownGitRepository } from "@/generated/types";
import type { CommitDraft } from "@/lib/commitDrafts";
import { getPathTail } from "@/lib/utils";

export function RecentRepositoryRow({
	onOpen,
	onRemove,
	repository,
}: {
	onOpen: () => void;
	onRemove: (confirmed?: CommitDraft) => Promise<void>;
	repository: KnownGitRepository;
}) {
	const [confirmingRemove, setConfirmingRemove] = useState(false);
	const row = useRef<HTMLButtonElement>(null);
	const path = repository.path ?? "";
	const label = repository.name || getPathTail(path) || "Repository";
	return (
		<>
			<ContextMenu>
				<ContextMenuTrigger className="block w-full">
					<Button
						className="h-auto w-full min-w-0 justify-start px-3 py-2"
						ref={row}
						data-repository-row
						onClick={onOpen}
						title={path || label}
						type="button"
						variant="ghost"
					>
						<span className="grid min-w-0 text-left">
							<span className="truncate font-medium">{label}</span>
							<span className="truncate font-mono text-muted-foreground text-xs">
								{path}
							</span>
						</span>
					</Button>
				</ContextMenuTrigger>
				<ContextMenuContent>
					<ContextMenuGroup>
						<ContextMenuLabel className="max-w-72 truncate font-mono">
							{label}
						</ContextMenuLabel>
					</ContextMenuGroup>
					<ContextMenuSeparator />
					<ContextMenuItem onClick={onOpen}>
						<FolderGit2 aria-hidden="true" /> Open in LovelyGit
					</ContextMenuItem>
					<ContextMenuItem
						onClick={() => void revealKnownRepository(repository.id)}
					>
						<FolderOpen aria-hidden="true" /> Show in File Explorer
					</ContextMenuItem>
					<ContextMenuSeparator />
					<ContextMenuItem
						className="text-foreground focus:bg-destructive/10 focus:text-foreground"
						onClick={() => setConfirmingRemove(true)}
					>
						<Trash2 className="text-destructive" aria-hidden="true" /> Remove
						from LovelyGit…
					</ContextMenuItem>
				</ContextMenuContent>
			</ContextMenu>
			{confirmingRemove && (
				<RemoveRepositoryDialog
					repository={repository}
					returnFocus={row}
					onClose={() => setConfirmingRemove(false)}
					onRemove={onRemove}
				/>
			)}
		</>
	);
}
