import {
	Box,
	File,
	FilePlus2,
	FileX2,
	Link2,
	SquareTerminal,
} from "@/components/icons/lovelyIcons";
import { Button } from "@/components/ui/button";
import type { CommitChangedFile } from "@/generated/types";
import { FileHistoryContextMenu } from "../FileHistory/FileHistoryContextMenu";
import { CommitChangedFileStats } from "./CommitChangedFileStats";
import {
	changedFileAccessibleLabel,
	changedFileAccessiblePath,
	changedFileDisplayPath,
	changedFileStatusLabel,
	shouldDescribeAsBinary,
} from "./commitChangedFilePresentation";

type Props = {
	file: CommitChangedFile;
	hasLineStats: boolean;
	index: number;
	onOpenBlame: (file: CommitChangedFile) => void;
	onOpenHistory: (file: CommitChangedFile) => void;
	onSelectFile: (file: CommitChangedFile) => void;
};

export function CommitChangedFileRow({
	file,
	hasLineStats,
	index,
	onOpenBlame,
	onOpenHistory,
	onSelectFile,
}: Props) {
	const Icon = statusIcon(file.status);
	const displayPath = changedFileDisplayPath(file);
	const accessiblePath = changedFileAccessiblePath(file);

	return (
		<FileHistoryContextMenu
			accessiblePath={accessiblePath}
			displayPath={displayPath}
			enableKeyboardTrigger
			onOpenBlame={() => onOpenBlame(file)}
			onOpen={() => onOpenHistory(file)}
			path={file.path}
		>
			<Button
				aria-label={changedFileAccessibleLabel(
					file,
					hasLineStats,
					accessiblePath,
				)}
				className="h-[42px] min-w-0 w-full justify-start gap-2 overflow-hidden rounded-none border-b px-0 py-1.5 font-normal hover:bg-accent/60"
				data-changed-file-index={index}
				onClick={() => onSelectFile(file)}
				title={displayPath}
				type="button"
				variant="ghost"
			>
				<Icon
					aria-hidden="true"
					className={statusColor(file.status)}
					size={15}
				/>
				<div className="min-w-0 flex-1 text-left">
					<div className="truncate font-mono text-xs text-foreground">
						{displayPath}
					</div>
					<div className="text-[10px] uppercase text-muted-foreground">
						{changedFileStatusLabel(file)}
						{shouldDescribeAsBinary(file) ? " binary" : ""}
					</div>
				</div>
				<CommitChangedFileStats file={file} visible={hasLineStats} />
			</Button>
		</FileHistoryContextMenu>
	);
}

export function changedFileKey(file: CommitChangedFile) {
	return `${file.status}:${file.oldPath ?? ""}:${file.path}`;
}

function statusIcon(status: string) {
	switch (status) {
		case "SubmoduleChanged":
			return Box;
		case "SymlinkChanged":
			return Link2;
		case "ModeChanged":
			return SquareTerminal;
		case "Added":
			return FilePlus2;
		case "Deleted":
			return FileX2;
		default:
			return File;
	}
}

function statusColor(status: string) {
	switch (status) {
		case "Added":
			return "shrink-0 text-emerald-600 dark:text-emerald-400";
		case "Deleted":
			return "shrink-0 text-red-600 dark:text-red-400";
		case "Modified":
		case "ModeChanged":
		case "SubmoduleChanged":
		case "SymlinkChanged":
		case "TypeChanged":
			return "shrink-0 text-amber-600 dark:text-amber-400";
		case "Renamed":
			return "shrink-0 text-primary";
		default:
			return "shrink-0 text-muted-foreground";
	}
}
