import { useVirtualizer } from "@tanstack/react-virtual";
import type { ReactNode } from "react";
import { useRef } from "react";
import { ChevronDown, ChevronRight } from "@/components/icons/lovelyIcons";
import type { WorkingTreeChangedFile } from "@/generated/types";
import { cn } from "@/lib/utils";
import { ChangedFileRow } from "./WorkingChangedFileRow";
import { WorkingChangesPager } from "./WorkingChangesPager";
import { fileKey } from "./WorkingChangesPanelParts";

const ROW_HEIGHT = 28;

export function WorkingChangesSection({
	actions,
	collapsed = false,
	emptyMessage,
	files,
	isBusy,
	onIndexCommand,
	onOpenFileBlame,
	onOpenFileHistory,
	onIgnorePath,
	onSelectFile,
	onToggle,
	onToggleSelected,
	onPageChange,
	pageOffset = 0,
	pinned = false,
	selectedKeys,
	title,
	totalCount = files.length,
	weight = 1,
}: WorkingChangesSectionProps) {
	const parentRef = useRef<HTMLDivElement>(null);
	const virtualizer = useVirtualizer({
		count: files.length,
		estimateSize: () => ROW_HEIGHT,
		getScrollElement: () => parentRef.current,
		overscan: 8,
	});
	const virtualRows = virtualizer.getVirtualItems();
	return (
		<section
			className={cn(
				"flex min-h-0 flex-col overflow-hidden rounded-md border bg-card",
				collapsed || files.length === 0 ? "flex-none" : null,
			)}
			data-working-changes-section={title.toLowerCase()}
			style={sectionStyle(files.length, collapsed, pinned, weight)}
		>
			<header className="flex min-h-8 shrink-0 flex-wrap items-center justify-between gap-1.5 border-b px-2 py-1">
				<button
					aria-expanded={!collapsed}
					className="flex min-w-0 items-center gap-1 rounded-sm text-left text-sm font-semibold text-foreground hover:text-primary disabled:pointer-events-none"
					disabled={!onToggle}
					onClick={onToggle}
					type="button"
				>
					{onToggle ? (
						collapsed ? (
							<ChevronRight aria-hidden="true" className="size-3.5" />
						) : (
							<ChevronDown aria-hidden="true" className="size-3.5" />
						)
					) : null}
					<h3 className="truncate">
						{title} ({totalCount})
					</h3>
				</button>
				<div className="flex flex-wrap items-center justify-end gap-1.5 [&>button]:h-6">
					{onPageChange && !collapsed ? (
						<WorkingChangesPager
							isBusy={isBusy}
							label={`${title} pages`}
							onPageChange={onPageChange}
							offset={pageOffset}
							pageLength={files.length}
							totalCount={totalCount}
						/>
					) : null}
					{collapsed ? null : actions}
				</div>
			</header>
			{collapsed ? null : (
				<div
					className="custom-scrollbar min-h-0 flex-1 overflow-x-hidden overflow-y-auto"
					key={pageOffset}
					ref={parentRef}
				>
					{files.length === 0 ? (
						<div className="p-3 text-sm text-muted-foreground">
							{emptyMessage}
						</div>
					) : (
						<div
							className="relative"
							style={{ height: `${virtualizer.getTotalSize()}px` }}
						>
							{virtualRows.map((virtualRow) => {
								const file = files[virtualRow.index];
								if (!file) return null;
								const selectable = canSelect(file);
								const actionLabel = singleFileActionLabel(file);
								return (
									<div
										className="absolute inset-x-0"
										data-index={virtualRow.index}
										key={fileKey(file)}
										ref={virtualizer.measureElement}
										style={{ transform: `translateY(${virtualRow.start}px)` }}
									>
										<ChangedFileRow
											compact
											file={file}
											isBusy={isBusy}
											isSelected={selectable && selectedKeys.has(fileKey(file))}
											onAction={
												actionLabel
													? () => runSingleFileAction(file, onIndexCommand)
													: undefined
											}
											onIgnore={(target) => onIgnorePath(file, target)}
											onOpenBlame={() => onOpenFileBlame(file)}
											onOpenHistory={() => onOpenFileHistory(file)}
											onSelect={() => onSelectFile(file)}
											onToggleSelected={
												selectable ? () => onToggleSelected(file) : undefined
											}
											rowActionLabel={actionLabel}
										/>
									</div>
								);
							})}
						</div>
					)}
				</div>
			)}
		</section>
	);
}

type WorkingChangesSectionProps = {
	actions: ReactNode;
	collapsed?: boolean;
	emptyMessage: string;
	files: WorkingTreeChangedFile[];
	isBusy: boolean;
	onIndexCommand: (
		commandType: "StageWorkingTreeFiles" | "UnstageWorkingTreeFiles",
		files: WorkingTreeChangedFile[],
		includeAll: boolean,
	) => void;
	onOpenFileBlame: (file: WorkingTreeChangedFile) => void;
	onOpenFileHistory: (file: WorkingTreeChangedFile) => void;
	onIgnorePath: (
		file: WorkingTreeChangedFile,
		target: "Local" | "Shared",
	) => void;
	onSelectFile: (file: WorkingTreeChangedFile) => void;
	onToggle?: () => void;
	onToggleSelected: (file: WorkingTreeChangedFile) => void;
	onPageChange?: (offset: number) => void;
	pageOffset?: number;
	pinned?: boolean;
	selectedKeys: Set<string>;
	title: string;
	totalCount?: number;
	weight?: number;
};

function sectionStyle(
	fileCount: number,
	collapsed: boolean,
	pinned: boolean,
	weight: number,
) {
	if (collapsed || fileCount === 0) return undefined;
	if (pinned)
		return { flex: "none", height: Math.min(128, 32 + fileCount * ROW_HEIGHT) };
	return { flexBasis: 0, flexGrow: weight, minHeight: 68 };
}

function canSelect(file: WorkingTreeChangedFile) {
	return (
		file.group === "Staged" ||
		file.group === "Unstaged" ||
		file.group === "Untracked"
	);
}

function runSingleFileAction(
	file: WorkingTreeChangedFile,
	onIndexCommand: WorkingChangesSectionProps["onIndexCommand"],
) {
	if (file.group === "Staged")
		onIndexCommand("UnstageWorkingTreeFiles", [file], false);
	else if (file.group === "Unstaged" || file.group === "Untracked")
		onIndexCommand("StageWorkingTreeFiles", [file], false);
}

function singleFileActionLabel(file: WorkingTreeChangedFile) {
	if (file.group === "Staged") return "Unstage";
	if (file.group === "Unstaged" || file.group === "Untracked") return "Stage";
	return undefined;
}
