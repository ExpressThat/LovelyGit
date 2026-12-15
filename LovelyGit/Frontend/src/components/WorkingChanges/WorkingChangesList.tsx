import { useMemo } from "react";
import {
	MinusSquare,
	SquareCheckBig,
	Trash2,
} from "@/components/icons/lovelyIcons";
import type {
	WorkingTreeChangedFile,
	WorkingTreeChangesResponse,
} from "@/generated/types";
import {
	useWorkingChangesListLayout,
	WorkingChangesListSplitter,
} from "./WorkingChangesListLayout";
import { ActionButton, selectedFiles } from "./WorkingChangesPanelParts";
import { WorkingChangesSection } from "./WorkingChangesSection";
import type { WorkingTreePagingState } from "./WorkingTreePaging";

export function splitWorkingChanges(changes: WorkingTreeChangesResponse) {
	const files = [
		...changes.unstaged,
		...changes.untracked,
		...changes.unmerged,
		...changes.staged,
	];
	return {
		conflictFiles: files.filter((file) => file.group === "Unmerged"),
		stagedFiles: files.filter((file) => file.group === "Staged"),
		unstagedFiles: files.filter(
			(file) => file.group === "Unstaged" || file.group === "Untracked",
		),
	};
}

export function countWorkingChanges(files: WorkingTreeChangedFile[]) {
	return files.length;
}

export function workingFilesOnly(files: WorkingTreeChangedFile[]) {
	return files.filter(
		(file) => file.group === "Unstaged" || file.group === "Untracked",
	);
}

export function stagedFilesOnly(files: WorkingTreeChangedFile[]) {
	return files.filter((file) => file.group === "Staged");
}

export function flattenWorkingChangesForTests(
	changes: WorkingTreeChangesResponse,
) {
	return [
		...changes.unstaged,
		...changes.untracked,
		...changes.unmerged,
		...changes.staged,
	];
}

export function WorkingChangesList(props: WorkingChangesListProps) {
	const {
		conflictFiles,
		isBusy,
		isLoading,
		onDiscardAll,
		onDiscardSelected,
		onIndexCommand,
		paging,
		selectedKeys,
		stagedFiles,
		unstagedFiles,
		workingFiles,
	} = props;
	const selectedUnstaged = useMemo(
		() => selectedFiles(unstagedFiles, selectedKeys),
		[unstagedFiles, selectedKeys],
	);
	const selectedWorking = workingFilesOnly(selectedUnstaged);
	const selectedStaged = useMemo(
		() => selectedFiles(stagedFiles, selectedKeys),
		[stagedFiles, selectedKeys],
	);
	const layout = useWorkingChangesListLayout();
	return (
		<div
			className="flex h-full min-h-0 flex-col gap-2"
			ref={layout.containerRef}
		>
			{conflictFiles.length > 0 ? (
				<WorkingChangesSection
					{...sectionCallbacks(props)}
					actions={null}
					emptyMessage="No unresolved conflicts."
					files={conflictFiles}
					pinned
					selectedKeys={selectedKeys}
					title="Conflicts"
				/>
			) : null}
			<WorkingChangesSection
				{...sectionCallbacks(props)}
				actions={
					<>
						<ActionButton
							ariaLabel="Stage all changes"
							disabled={isBusy || workingFiles.length === 0}
							icon={<SquareCheckBig aria-hidden="true" size={14} />}
							label="Stage all"
							onClick={() => onIndexCommand("StageWorkingTreeFiles", [], true)}
						/>
						<ActionButton
							ariaLabel={paging ? "Discard page" : "Discard all changes"}
							disabled={isBusy || workingFiles.length === 0}
							icon={<Trash2 aria-hidden="true" size={14} />}
							label={paging ? "Discard page" : "Discard all"}
							onClick={onDiscardAll}
						/>
						{selectedWorking.length > 0 ? (
							<ActionButton
								disabled={isBusy}
								icon={<SquareCheckBig aria-hidden="true" size={14} />}
								label={`Stage ${selectedWorking.length}`}
								onClick={() =>
									onIndexCommand(
										"StageWorkingTreeFiles",
										selectedWorking,
										false,
									)
								}
							/>
						) : null}
						{selectedWorking.length > 0 ? (
							<ActionButton
								disabled={isBusy}
								icon={<Trash2 aria-hidden="true" size={14} />}
								label={`Discard ${selectedWorking.length}`}
								onClick={() => onDiscardSelected(selectedWorking)}
							/>
						) : null}
					</>
				}
				collapsed={layout.unstagedCollapsed}
				emptyMessage={
					isLoading ? "Checking the working tree." : "No unstaged changes."
				}
				files={unstagedFiles}
				onPageChange={
					paging
						? (offset) => void paging.loadPage("Working", offset)
						: undefined
				}
				onToggle={() => layout.setUnstagedCollapsed((value) => !value)}
				pageOffset={paging?.workingOffset}
				selectedKeys={selectedKeys}
				title="Unstaged files"
				totalCount={paging?.workingCount}
				weight={layout.unstagedWeight}
			/>
			{!layout.unstagedCollapsed && !layout.stagedCollapsed ? (
				<WorkingChangesListSplitter
					onPointerDown={layout.startResize}
					onResizeBy={layout.resizeBy}
					value={layout.unstagedWeight}
				/>
			) : null}
			<WorkingChangesSection
				{...sectionCallbacks(props)}
				actions={
					<>
						<ActionButton
							ariaLabel="Unstage all changes"
							disabled={isBusy || stagedFiles.length === 0}
							icon={<MinusSquare aria-hidden="true" size={14} />}
							label="Unstage all"
							onClick={() =>
								onIndexCommand("UnstageWorkingTreeFiles", [], true)
							}
						/>
						{selectedStaged.length > 0 ? (
							<ActionButton
								disabled={isBusy}
								icon={<MinusSquare aria-hidden="true" size={14} />}
								label={`Unstage ${selectedStaged.length}`}
								onClick={() =>
									onIndexCommand(
										"UnstageWorkingTreeFiles",
										selectedStaged,
										false,
									)
								}
							/>
						) : null}
					</>
				}
				collapsed={layout.stagedCollapsed}
				emptyMessage="No staged changes."
				files={stagedFiles}
				onPageChange={
					paging
						? (offset) => void paging.loadPage("Staged", offset)
						: undefined
				}
				onToggle={() => layout.setStagedCollapsed((value) => !value)}
				pageOffset={paging?.stagedOffset}
				selectedKeys={selectedKeys}
				title="Staged files"
				totalCount={paging?.stagedCount}
				weight={2 - layout.unstagedWeight}
			/>
		</div>
	);
}

function sectionCallbacks(props: WorkingChangesListProps) {
	return {
		isBusy: props.isBusy,
		onIndexCommand: props.onIndexCommand,
		onOpenFileBlame: props.onOpenFileBlame,
		onOpenFileHistory: props.onOpenFileHistory,
		onIgnorePath: props.onIgnorePath,
		onSelectFile: props.onSelectFile,
		onToggleSelected: props.onToggleSelected,
	};
}

type WorkingChangesListProps = {
	conflictFiles: WorkingTreeChangedFile[];
	isBusy: boolean;
	isLoading: boolean;
	onDiscardAll: () => void;
	onDiscardSelected: (files: WorkingTreeChangedFile[]) => void;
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
	onToggleSelected: (file: WorkingTreeChangedFile) => void;
	paging?: WorkingTreePagingState | null;
	selectedKeys: Set<string>;
	stagedFiles: WorkingTreeChangedFile[];
	unstagedFiles: WorkingTreeChangedFile[];
	workingFiles: WorkingTreeChangedFile[];
};
