import { useMemo } from "react";
import { copyToClipboard } from "@/components/CommitGraph/utils/clipboard";
import {
	openRemoteWebResource,
	openRepositoryTerminal,
	revealKnownRepository,
} from "@/components/TopNavBar/components/RepositoryCommands";

import { useRepositoryContext } from "@/lib/repositoryContext";
import { createPaletteItems } from "./commandPaletteItems";

export type PaletteOptions = {
	repositoryReady?: boolean;
	onOpenChange: (open: boolean) => void;
	onOpenCommitSearch: () => void;
	onCreateBranch: () => void;
	onManageRemotes: () => void;
	onManageStashes: () => void;
	onOpenSettings: () => void;
	onOpenWorkingChanges: () => void;
	onRefreshRepository: () => void | Promise<void>;
	open: boolean;
};

export function usePaletteItems({
	repositoryReady = true,
	onOpenChange,
	onOpenCommitSearch,
	onCreateBranch,
	onManageRemotes,
	onManageStashes,
	onOpenSettings,
	onOpenWorkingChanges,
	onRefreshRepository,
}: PaletteOptions) {
	const {
		currentRepository,
		currentRepositoryId: selectedRepositoryId,
		repositories,
		isLoadingRepositories,
		repositoryListError,
		reloadRepositories,
		setCurrentRepositoryId,
	} = useRepositoryContext();
	const currentRepositoryId = repositoryReady ? selectedRepositoryId : null;
	const items = useMemo(
		() =>
			createPaletteItems({
				currentRepositoryId,
				currentRepositoryPath: currentRepository?.path ?? null,
				onClose: () => onOpenChange(false),
				onCopyRepositoryPath: () => {
					if (currentRepository?.path)
						void copyToClipboard(currentRepository.path, "Repository path");
				},
				onCreateBranch,
				onManageRemotes,
				onManageStashes,
				onOpenCommitSearch,
				onOpenSettings,
				onOpenRemote: () => {
					if (currentRepositoryId)
						void openRemoteWebResource(currentRepositoryId, "Repository");
				},
				onOpenTerminal: () => {
					if (currentRepositoryId)
						void openRepositoryTerminal(currentRepositoryId);
				},
				onOpenWorkingChanges,
				onRefreshRepository,
				onRevealRepository: () => {
					if (currentRepositoryId)
						void revealKnownRepository(currentRepositoryId);
				},
				repositories,
				setCurrentRepositoryId,
			}),
		[
			currentRepository,
			currentRepositoryId,
			onOpenChange,
			onCreateBranch,
			onManageRemotes,
			onManageStashes,
			onOpenCommitSearch,
			onOpenSettings,
			onOpenWorkingChanges,
			onRefreshRepository,
			repositories,
			setCurrentRepositoryId,
		],
	);
	return {
		items,
		isLoadingRepositories,
		repositoryListError,
		reloadRepositories,
	};
}
