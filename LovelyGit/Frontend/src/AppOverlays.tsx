import {
	PrimaryCommandPalette,
	PrimarySettingsDialog,
} from "./AppPrimaryOverlays";
import {
	DeferredCommitSearchDialog,
	DeferredFileBlameDialog,
	DeferredFileHistoryDialog,
	DeferredStashDialog,
} from "./AppSecondaryOverlays";
import type { FileBlameTarget } from "./components/FileBlame/FileBlameDialog";
import type { FileHistoryTarget } from "./components/FileHistory/FileHistoryDialog";
import { LovelyToaster } from "./components/Toasts/LovelyToaster";
import {
	LazyCreateBranchDialog,
	LazyRemoteManagerDialog,
} from "./components/TopNavBar/components/LazyRepositoryDialogs";
import { useRetainedSurface } from "./useRetainedSurface";

export function AppOverlays({
	fileHistoryTarget,
	fileBlameTarget,
	createBranchOpen,
	canCreateStash,
	currentBranchName,
	isCommitSearchOpen,
	isCommandPaletteOpen,
	remoteManagerOpen,
	settingsOpen,
	stashOpen,
	onFileHistoryOpenChange,
	onFileBlameOpenChange,
	onSearchOpenChange,
	onCommandPaletteOpenChange,
	onBranchChanged,
	onCreateBranchOpenChange,
	onOpenSettings,
	onRemoteManagerOpenChange,
	onSettingsOpenChange,
	onStashOpenChange,
	onRepositoryChanged,
	onOpenWorkingChanges,
	onRefreshRepository,
	onSelectCommit,
	repositoryId,
}: {
	fileHistoryTarget: FileHistoryTarget | null;
	fileBlameTarget: FileBlameTarget | null;
	createBranchOpen: boolean;
	canCreateStash: boolean;
	currentBranchName: string | null;
	isCommitSearchOpen: boolean;
	isCommandPaletteOpen: boolean;
	remoteManagerOpen: boolean;
	settingsOpen: boolean;
	stashOpen: boolean;
	onFileHistoryOpenChange: (open: boolean) => void;
	onFileBlameOpenChange: (open: boolean) => void;
	onSearchOpenChange: (open: boolean) => void;
	onCommandPaletteOpenChange: (open: boolean) => void;
	onBranchChanged: (branchName: string) => void;
	onCreateBranchOpenChange: (open: boolean) => void;
	onOpenSettings: () => void;
	onRemoteManagerOpenChange: (open: boolean) => void;
	onSettingsOpenChange: (open: boolean) => void;
	onStashOpenChange: (open: boolean) => void;
	onRepositoryChanged: () => void;
	onOpenWorkingChanges: () => void;
	onRefreshRepository: () => void | Promise<void>;
	onSelectCommit: (commitHash: string) => void;
	repositoryId: string | null;
}) {
	const retainSearch = useRetainedSurface(isCommitSearchOpen);
	const retainHistory = useRetainedSurface(fileHistoryTarget !== null);
	const retainBlame = useRetainedSurface(fileBlameTarget !== null);
	const retainPalette = useRetainedSurface(isCommandPaletteOpen);
	const retainStash = useRetainedSurface(stashOpen);
	const retainSettings = useRetainedSurface(settingsOpen);
	return (
		<>
			<LazyCreateBranchDialog
				currentBranchName={currentBranchName}
				onBranchChanged={onBranchChanged}
				onOpenChange={onCreateBranchOpenChange}
				onRepositoryChanged={onRepositoryChanged}
				open={createBranchOpen}
				repositoryId={repositoryId}
			/>
			<LazyRemoteManagerDialog
				onOpenChange={onRemoteManagerOpenChange}
				open={remoteManagerOpen}
				repositoryId={repositoryId}
			/>
			{retainSettings ? (
				<PrimarySettingsDialog
					onOpenChange={onSettingsOpenChange}
					open={settingsOpen}
					showTrigger={false}
				/>
			) : null}
			{retainStash && repositoryId ? (
				<DeferredStashDialog
					canCreate={canCreateStash}
					onOpenChange={onStashOpenChange}
					onRepositoryChanged={onRepositoryChanged}
					open={stashOpen}
					repositoryId={repositoryId}
					showTrigger={false}
				/>
			) : null}
			{retainPalette ? (
				<PrimaryCommandPalette
					repositoryReady={Boolean(repositoryId)}
					onCreateBranch={() => onCreateBranchOpenChange(true)}
					onManageRemotes={() => onRemoteManagerOpenChange(true)}
					onManageStashes={() => onStashOpenChange(true)}
					onOpenChange={onCommandPaletteOpenChange}
					onOpenCommitSearch={() => onSearchOpenChange(true)}
					onOpenSettings={onOpenSettings}
					onOpenWorkingChanges={onOpenWorkingChanges}
					onRefreshRepository={onRefreshRepository}
					open={isCommandPaletteOpen}
				/>
			) : null}
			{retainSearch ? (
				<DeferredCommitSearchDialog
					onOpenChange={onSearchOpenChange}
					onSelectCommit={onSelectCommit}
					open={isCommitSearchOpen && Boolean(repositoryId)}
					repositoryId={repositoryId}
				/>
			) : null}
			{retainHistory ? (
				<DeferredFileHistoryDialog
					onOpenChange={onFileHistoryOpenChange}
					onSelectCommit={onSelectCommit}
					repositoryId={repositoryId}
					target={fileHistoryTarget}
				/>
			) : null}
			{retainBlame ? (
				<DeferredFileBlameDialog
					onOpenChange={onFileBlameOpenChange}
					onSelectCommit={onSelectCommit}
					repositoryId={repositoryId}
					target={fileBlameTarget}
				/>
			) : null}
			<LovelyToaster />
		</>
	);
}
