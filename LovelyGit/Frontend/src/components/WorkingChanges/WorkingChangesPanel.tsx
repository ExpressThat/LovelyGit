import { useRef, useState } from "react";
import type {
	WorkingTreeChangedFile,
	WorkingTreeChangesResponse,
} from "@/generated/types";
import { CommitStagedForm } from "./CommitStagedForm";
import {
	clearCompletedOptimisticIgnore,
	type OptimisticWorkingTreeView,
} from "./OptimisticWorkingTreeIgnore";
import { applyOptimisticStash } from "./OptimisticWorkingTreeStash";
import { RepositoryOperationBanner } from "./RepositoryOperationBanner";
import { StashDialog } from "./StashDialog";
import { useUndoLastCommit } from "./useUndoLastCommit";
import { useWorkingChangesPanelActions } from "./useWorkingChangesPanelActions";
import {
	splitWorkingChanges,
	WorkingChangesList,
	workingFilesOnly,
} from "./WorkingChangesList";
import { WorkingChangesPanelDialogs } from "./WorkingChangesPanelDialogs";
import {
	selectedStashPaths,
	WorkingChangesHeader,
} from "./WorkingChangesPanelParts";
import type { WorkingTreePagingState } from "./WorkingTreePaging";
export function WorkingChangesPanel({
	changes,
	error,
	isLoading,
	onRefresh,
	onCommitSuccess,
	onOpenFileBlame,
	onOpenFileHistory,
	onSelectFile,
	paging,
	repositoryId,
	totalCount,
}: {
	changes: WorkingTreeChangesResponse | null;
	error: string | null;
	isLoading: boolean;
	onCommitSuccess: () => Promise<void> | void;
	onRefresh: () => Promise<void> | void;
	onOpenFileBlame: (file: WorkingTreeChangedFile) => void;
	onOpenFileHistory: (file: WorkingTreeChangedFile) => void;
	onSelectFile: (file: WorkingTreeChangedFile) => void;
	paging?: WorkingTreePagingState | null;
	repositoryId: string;
	totalCount: number;
}) {
	const [isCommitComposerOpen, setIsCommitComposerOpen] = useState(false);
	const [optimisticView, setOptimisticView] =
		useState<OptimisticWorkingTreeView | null>(null);
	const optimisticViewRef = useRef<OptimisticWorkingTreeView | null>(null);
	const activeRepositoryIdRef = useRef(repositoryId);
	activeRepositoryIdRef.current = repositoryId;
	const optimisticChanges =
		optimisticView?.repositoryId === repositoryId
			? optimisticView.changes
			: null;
	const setOptimisticChanges = (
		nextChanges: WorkingTreeChangesResponse | null,
	) => {
		const next = nextChanges ? { changes: nextChanges, repositoryId } : null;
		optimisticViewRef.current = next;
		setOptimisticView(next);
	};
	const clearOptimisticChanges = (expected: WorkingTreeChangesResponse) => {
		optimisticViewRef.current = clearCompletedOptimisticIgnore(
			optimisticViewRef.current,
			repositoryId,
			expected,
		);
		setOptimisticView((current) =>
			clearCompletedOptimisticIgnore(current, repositoryId, expected),
		);
	};
	const visibleChanges = optimisticChanges ??
		changes ?? {
			isComplete: true,
			staged: [],
			unstaged: [],
			untracked: [],
			unmerged: [],
			totalCount,
		};
	const { conflictFiles, stagedFiles, unstagedFiles } =
		splitWorkingChanges(visibleChanges);
	const workingFiles = workingFilesOnly(unstagedFiles);
	const {
		actionError,
		commitBody,
		commitStagedChanges,
		commitTitle,
		discardReview,
		discardWorkingChanges,
		isBusy,
		ignorePath,
		amendPreview,
		isCommitting,
		isLoadingAmendMessage,
		isSigningCommit,
		isMutating,
		runIndexCommand,
		restoreCommitDraft,
		selectedKeys,
		setCommitBody,
		setCommitTitle,
		setDiscardFiles,
		setIsSigningCommit,
		toggleSelected,
		toggleAmend,
	} = useWorkingChangesPanelActions({
		clearOptimisticChanges,
		changes: visibleChanges,
		isOptimisticChangesCurrent: (expected) =>
			activeRepositoryIdRef.current === repositoryId &&
			optimisticViewRef.current?.repositoryId === repositoryId &&
			optimisticViewRef.current.changes === expected,
		onCommitSuccess,
		onRefresh,
		repositoryId,
		setOptimisticChanges,
	});
	const undo = useUndoLastCommit({
		onSuccess: async (message) => {
			restoreCommitDraft(message.title, message.body);
			await onCommitSuccess();
		},
		repositoryId,
	});
	const controlsBusy =
		isBusy ||
		undo.isBusy ||
		paging?.isLoading === true ||
		(visibleChanges.isComplete === false && !paging);
	const stashPaths = selectedStashPaths(visibleChanges, selectedKeys);
	return (
		<div
			aria-busy={controlsBusy}
			className="custom-scrollbar flex h-full min-h-0 flex-col gap-2 overflow-y-auto p-2 text-left text-sm"
			data-working-changes-panel
		>
			<WorkingChangesHeader
				actions={
					<StashDialog
						canCreate={(paging?.totalCount ?? visibleChanges.totalCount) > 0}
						onCreateSuccess={(selectedOnly, paths, includeUntracked) =>
							setOptimisticChanges(
								applyOptimisticStash(
									visibleChanges,
									selectedOnly,
									paths,
									includeUntracked,
								),
							)
						}
						onRepositoryChanged={async () => {
							try {
								await onCommitSuccess();
							} finally {
								setOptimisticChanges(null);
							}
						}}
						repositoryId={repositoryId}
						selectedPaths={stashPaths}
					/>
				}
				isLoading={isLoading}
				isStatusComplete={visibleChanges.isComplete || Boolean(paging)}
				onRefresh={onRefresh}
				totalCount={paging?.totalCount ?? visibleChanges.totalCount}
			/>
			{error || actionError ? (
				<div
					className="rounded-md border border-destructive/40 bg-destructive/10 p-3 text-sm text-foreground"
					role="alert"
				>
					{actionError ?? error}
				</div>
			) : null}
			<RepositoryOperationBanner
				conflictCount={paging?.unmergedCount ?? visibleChanges.unmerged.length}
				onRefresh={onRefresh}
				onRepositoryChanged={onCommitSuccess}
				repositoryId={repositoryId}
				workingTreeCount={paging?.totalCount ?? visibleChanges.totalCount}
				workingTreeRevision={changes}
			/>
			<div
				className={`flex-1 overflow-hidden ${isCommitComposerOpen ? "min-h-[168px]" : "min-h-0"}`}
				data-working-changes-list-region
			>
				<WorkingChangesList
					conflictFiles={conflictFiles}
					isBusy={controlsBusy}
					isLoading={!changes && isLoading}
					onDiscardAll={() => setDiscardFiles(workingFiles)}
					onDiscardSelected={setDiscardFiles}
					onIndexCommand={(commandType, files, includeAll) =>
						void runIndexCommand(commandType, files, includeAll)
					}
					onOpenFileHistory={onOpenFileHistory}
					onIgnorePath={(file, target) => void ignorePath(file.path, target)}
					onOpenFileBlame={onOpenFileBlame}
					onSelectFile={onSelectFile}
					onToggleSelected={toggleSelected}
					paging={paging}
					selectedKeys={selectedKeys}
					stagedFiles={stagedFiles}
					unstagedFiles={unstagedFiles}
					workingFiles={workingFiles}
				/>
			</div>
			{conflictFiles.length === 0 ? (
				<CommitStagedForm
					canCommit={
						(paging?.stagedCount ?? stagedFiles.length) > 0 || !!amendPreview
					}
					commitBody={commitBody}
					commitTitle={commitTitle}
					isBusy={controlsBusy}
					isExpanded={isCommitComposerOpen}
					amendPreview={amendPreview}
					isCommitting={isCommitting}
					isLoadingAmendMessage={isLoadingAmendMessage}
					isSigningCommit={isSigningCommit}
					onAmendChange={(enabled) => void toggleAmend(enabled)}
					onCommit={() => void commitStagedChanges()}
					onCommitBodyChange={setCommitBody}
					onCommitTitleChange={setCommitTitle}
					onExpandedChange={setIsCommitComposerOpen}
					onSigningChange={setIsSigningCommit}
					onUndo={() => void undo.open()}
					repositoryId={repositoryId}
					stagedCount={paging?.stagedCount ?? stagedFiles.length}
					undoButtonRef={undo.triggerRef}
				/>
			) : null}
			<WorkingChangesPanelDialogs
				discardReview={discardReview}
				isMutating={isMutating}
				onDiscardFilesChange={setDiscardFiles}
				onDiscardWorkingChanges={() => void discardWorkingChanges()}
				undo={undo}
			/>
		</div>
	);
}
