import {
	File,
	FilePlus2,
	FileQuestion,
	FileX2,
	GitPullRequestArrow,
} from "@/components/icons/lovelyIcons";
import { Checkbox } from "@/components/ui/checkbox";
import type { WorkingTreeChangedFile } from "@/generated/types";
import { FileHistoryContextMenu } from "../FileHistory/FileHistoryContextMenu";
import { workingTreeDisplayPath } from "./WorkingTreeFileDiffHelpers";

export function ChangedFileRow({
	compact = false,
	file,
	hideGroupLabel = false,
	isBusy = false,
	isSelected = false,
	onAction,
	onOpenBlame,
	onOpenHistory,
	onIgnore,
	onSelect,
	onToggleSelected,
	rowActionLabel,
}: {
	compact?: boolean;
	file: WorkingTreeChangedFile;
	hideGroupLabel?: boolean;
	isBusy?: boolean;
	isSelected?: boolean;
	onAction?: () => void;
	onOpenBlame: () => void;
	onOpenHistory: () => void;
	onIgnore?: (target: "Local" | "Shared") => void;
	onSelect: () => void;
	onToggleSelected?: () => void;
	rowActionLabel?: string;
}) {
	const Icon = statusIcon(file.status, file.group);
	const displayPath = workingTreeDisplayPath(file);
	const handleFileClick = () => {
		onSelect();
	};

	return (
		<div
			className={`group/file-row flex w-full items-center gap-2 border-b text-left hover:bg-accent/60 last:border-b-0 ${compact ? "min-h-7" : "min-h-9"}`}
		>
			{onToggleSelected ? (
				<div className="ml-1 inline-flex size-5 shrink-0 items-center justify-center">
					<Checkbox
						aria-label={`Select ${displayPath}`}
						checked={isSelected}
						onClick={(event) => event.stopPropagation()}
						onCheckedChange={onToggleSelected}
					/>
				</div>
			) : null}
			<FileHistoryContextMenu
				blameLabel="View line blame at HEAD…"
				canBlame={file.group !== "Untracked" && file.status !== "Added"}
				enableKeyboardTrigger
				onIgnoreLocal={
					file.group === "Untracked" && onIgnore
						? () => onIgnore("Local")
						: undefined
				}
				onIgnoreShared={
					file.group === "Untracked" && onIgnore
						? () => onIgnore("Shared")
						: undefined
				}
				onOpen={onOpenHistory}
				onOpenBlame={onOpenBlame}
				path={displayPath}
			>
				<button
					className={`flex w-full min-w-0 flex-1 items-center gap-2 text-left ${compact ? "py-0.5" : "py-1.5"}`}
					onClick={handleFileClick}
					type="button"
				>
					<Icon
						aria-hidden="true"
						className={statusColor(file.status, file.group)}
						size={15}
					/>
					<div
						className={
							compact
								? "flex min-w-0 flex-1 items-center gap-2 text-left"
								: "min-w-0 flex-1 text-left"
						}
					>
						<div
							className="truncate font-mono text-xs text-foreground"
							title={displayPath}
						>
							{displayPath}
						</div>
						<div
							className={`${compact ? "shrink-0 rounded bg-muted px-1 py-0.5 text-[9px]" : "text-[10px]"} uppercase text-muted-foreground`}
						>
							{compact || hideGroupLabel
								? file.status
								: `${file.group} ${file.status}`}
							{file.isBinary ? " binary" : ""}
						</div>
					</div>
					<div className="shrink-0 font-mono text-xs">
						<span className="text-emerald-600 dark:text-emerald-400">
							+{file.additions}
						</span>{" "}
						<span className="text-red-600 dark:text-red-400">
							-{file.deletions}
						</span>
					</div>
				</button>
			</FileHistoryContextMenu>
			{onAction && rowActionLabel ? (
				<button
					className="mr-1 hidden h-6 shrink-0 items-center rounded border bg-background px-2 text-[10px] font-semibold uppercase text-muted-foreground hover:bg-accent hover:text-accent-foreground disabled:pointer-events-none disabled:opacity-40 group-hover/file-row:inline-flex"
					disabled={isBusy}
					onClick={(event) => {
						event.stopPropagation();
						onAction();
					}}
					type="button"
				>
					{rowActionLabel}
				</button>
			) : null}
		</div>
	);
}

function statusIcon(status: string, group: string) {
	if (group === "Unmerged") {
		return GitPullRequestArrow;
	}
	switch (status) {
		case "Added":
			return FilePlus2;
		case "Deleted":
			return FileX2;
		case "Unmerged":
			return FileQuestion;
		default:
			return File;
	}
}

function statusColor(status: string, group: string) {
	if (group === "Unmerged") {
		return "shrink-0 text-violet-600 dark:text-violet-400";
	}
	switch (status) {
		case "Added":
			return "shrink-0 text-emerald-600 dark:text-emerald-400";
		case "Deleted":
			return "shrink-0 text-red-600 dark:text-red-400";
		default:
			return "shrink-0 text-amber-600 dark:text-amber-400";
	}
}
