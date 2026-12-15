import { CommitGraphRows } from "./CommitGraphRows";
import type { CommitGraphViewProps } from "./CommitGraphViewProps";
import { BranchManagementDialogs } from "./components/BranchManagementDialogs";
import { CommitGraphHeader } from "./components/CommitGraphHeader";
import { CommitGraphHorizontalScrollbar } from "./components/CommitGraphHorizontalScrollbar";
import { CommitGraphOperationDialogs } from "./components/CommitGraphOperationDialogs";
import { CommitHistoryNotice } from "./components/CommitHistoryNotice";
import { CommitMultiSelectionBar } from "./components/CommitMultiSelectionBar";
import { RefsPanel } from "./components/RefsPanel";
import { TagManagementDialogs } from "./components/TagManagementDialogs";
import { WorktreeManagementDialogs } from "./components/WorktreeManagementDialogs";
import { useBranchCreation } from "./hooks/useBranchCreation";
import { useBranchWorktreeControllers } from "./hooks/useBranchWorktreeControllers";
import { useCommitGraphData } from "./hooks/useCommitGraphData";
import {
	useCommitGraphDialogs,
	useNotifyCurrentBranch,
} from "./hooks/useCommitGraphDialogs";
import { useCommitGraphViewport } from "./hooks/useCommitGraphViewport";
import { useCommitMultiSelection } from "./hooks/useCommitMultiSelection";
import { useCommitPatchActions } from "./hooks/useCommitPatchActions";
import { useRepositoryRefs } from "./hooks/useRepositoryRefs";
import { createSelectedCommitActions } from "./hooks/useSelectedCommitActions";
import { graphTableMinimum } from "./utils/columns";
import { buildCommitGraphRefView } from "./utils/commitGraphRefView";
export function CommitGraphView({
	onCurrentBranchNameChange,
	onOpenWorkingChanges,
	onRepositoryChanged,
	onSelectCommit,
	refreshToken = 0,
	repositoryId,
	selectedCommitHash,
}: CommitGraphViewProps) {
	const dialogs = useCommitGraphDialogs();
	const patchActions = useCommitPatchActions(repositoryId);
	const history = useCommitGraphData(refreshToken);
	const {
		currentBranchName,
		remotePrefixes,
		refRowsByHash,
		rows,
		updateLocalBranchRef,
	} = history;
	const repositoryRefs = useRepositoryRefs(repositoryId, refreshToken);
	const commitSelection = useCommitMultiSelection(repositoryId, rows);
	const selectedActions = createSelectedCommitActions({
		dialogs,
		patchActions,
		selection: commitSelection,
	});
	const {
		branchNames,
		branchUpstreams,
		currentHeadHash,
		existingTagNames,
		remoteBranchNames,
		tagRemoteName,
	} = buildCommitGraphRefView(
		repositoryRefs.refs,
		remotePrefixes,
		currentBranchName,
	);
	const {
		branchController,
		manageBranch,
		reflogController,
		tagController,
		worktreeController,
	} = useBranchWorktreeControllers({
		currentBranchName,
		onCurrentBranchNameChange: (name) => onCurrentBranchNameChange?.(name),
		onLocalBranchChanged: (oldName, newName) => {
			repositoryRefs.updateLocalBranch(oldName, newName);
			updateLocalBranchRef(oldName, newName);
		},
		onRepositoryChanged,
		onUpstreamChanged: repositoryRefs.updateBranchUpstream,
		onWorktreeLockChanged: repositoryRefs.updateWorktreeLock,
		onWorktreeRemoved: repositoryRefs.removeWorktree,
		onWorktreesChanged: repositoryRefs.refresh,
		remoteName: tagRemoteName,
		repositoryId,
	});
	const branchCreation = useBranchCreation();
	useNotifyCurrentBranch(currentBranchName, onCurrentBranchNameChange);
	const viewport = useCommitGraphViewport({
		ensureRangeLoaded: history.ensureRangeLoaded,
		laneCount: history.laneCount,
		repositoryId,
		totalRows: history.totalRows,
		isInitialLoading: history.isInitialLoading,
	});
	return (
		<>
			<section className="h-full w-full overflow-hidden bg-background">
				<div className="flex h-full w-full min-w-0">
					<RefsPanel
						branchMutationBusy={branchController.busyBranch !== null}
						branchRemoteName={tagRemoteName}
						currentBranchName={currentBranchName}
						onBranchAction={manageBranch}
						onCreateBranchFromTag={branchCreation.createFromTag}
						onIntegrateBranch={dialogs.integrateBranch}
						onSelectCommit={onSelectCommit}
						onTagAction={tagController.manageTag}
						remotePrefixes={remotePrefixes}
						refRowsByHash={refRowsByHash}
						repositoryRefs={repositoryRefs.refs}
						rows={rows}
						tagMutationBusy={tagController.busyTag !== null}
						tagRemoteName={tagRemoteName}
						worktreeController={worktreeController}
					/>
					<div className="flex h-full min-w-0 flex-1 flex-col">
						<CommitHistoryNotice
							history={history}
							historyRef={viewport.scrollRef}
							references={repositoryRefs}
						/>
						<div
							ref={viewport.viewportRef}
							className="custom-scrollbar min-h-0 min-w-0 flex-1 overflow-x-auto overflow-y-hidden"
						>
							<div
								className="flex h-full flex-col"
								style={{ minWidth: graphTableMinimum }}
							>
								<CommitGraphHeader
									isInitialLoading={history.isInitialLoading}
									{...viewport.headerProps}
									templateColumns={viewport.templateColumns}
								/>
								<CommitMultiSelectionBar
									cherryPickDisabled={
										currentBranchName === null ||
										Boolean(
											currentHeadHash &&
												commitSelection.hashes.has(currentHeadHash),
										)
									}
									count={commitSelection.count}
									onCherryPick={() =>
										selectedActions.openOperation("cherry-pick")
									}
									onClear={commitSelection.clear}
									onCompare={selectedActions.openComparison}
									onCopyPatchSeries={() =>
										selectedActions.runPatchSeries("copy")
									}
									onRevert={() => selectedActions.openOperation("revert")}
									onSavePatchSeries={() =>
										selectedActions.runPatchSeries("save")
									}
									revertDisabled={currentBranchName === null}
									seriesBusyAction={patchActions.seriesBusyAction}
								/>
								<section
									id="commit-graph-history"
									aria-label="Commit history"
									tabIndex={-1}
									ref={viewport.scrollRef}
									className="custom-scrollbar relative min-h-0 w-full flex-1 focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-inset focus-visible:ring-ring overflow-x-hidden overflow-y-auto bg-[repeating-linear-gradient(to_bottom,var(--background)_0,var(--background)_21px,var(--card)_21px,var(--card)_22px)]"
								>
									<div
										className="relative h-full w-full"
										style={{ height: `${viewport.contentHeight}px` }}
									>
										<CommitGraphRows
											actions={{
												branchController,
												branchCreation,
												dialogs,
												manageBranch,
												onSelectCommit,
												patchActions,
												tagController,
												virtualItems: viewport.virtualItems,
											}}
											rows={rows}
											selection={commitSelection}
											view={{
												currentBranchName,
												currentHeadHash,
												graphContentWidth: viewport.graphContentWidth,
												graphScrollLeft: viewport.graphScrollLeft,
												remotePrefixes,
												repositoryId,
												selectedCommitHash,
												tagRemoteName,
												templateColumns: viewport.templateColumns,
											}}
										/>
									</div>
								</section>
								<CommitGraphHorizontalScrollbar
									contentWidth={viewport.graphContentWidth}
									onScrollLeftChange={viewport.setGraphScrollLeft}
									scrollerRef={viewport.graphScrollerRef}
									scrollLeft={viewport.graphScrollLeft}
									templateColumns={viewport.templateColumns}
									viewportWidth={viewport.graphViewportWidth}
								/>
							</div>
						</div>
					</div>
				</div>
			</section>
			<CommitGraphOperationDialogs
				branchCreationSource={branchCreation.source}
				branchNames={branchNames}
				currentBranchName={currentBranchName}
				dialogs={dialogs}
				onCreateBranchFromReflog={branchCreation.createFromReflog}
				onOpenWorkingChanges={onOpenWorkingChanges}
				onBranchCreationClose={branchCreation.close}
				onCurrentBranchNameChange={(name) => onCurrentBranchNameChange?.(name)}
				onRepositoryChanged={onRepositoryChanged}
				repositoryId={repositoryId}
				repositoryRefs={repositoryRefs.refs}
				reflogController={reflogController}
			/>
			<BranchManagementDialogs
				branchNames={branchNames}
				controller={branchController}
				currentBranchName={currentBranchName}
				onIntegrateBranch={dialogs.integrateBranch}
				remoteBranches={remoteBranchNames}
				repositoryId={repositoryId}
				upstreams={branchUpstreams}
			/>
			<TagManagementDialogs
				controller={tagController}
				existingTagNames={existingTagNames}
				onCreateOpenChange={dialogs.setTagCommit}
				onRepositoryChanged={onRepositoryChanged}
				remoteName={tagRemoteName}
				repositoryId={repositoryId}
				tagCommit={dialogs.tagCommit}
			/>
			<WorktreeManagementDialogs
				controller={worktreeController}
				repositoryRefs={repositoryRefs.refs}
			/>
		</>
	);
}
