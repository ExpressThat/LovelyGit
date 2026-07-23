import type { Dispatch, SetStateAction } from "react";
import { AppCommitDetailsPanel } from "./AppCommitDetailsPanel";
import * as LazySurfaces from "./AppLazySurfaces";
import { type DetailsPanelState, panelTitle } from "./AppPanelState";
import { SlidingDetailsPanel } from "./components/DetailsPanel/SlidingDetailsPanel";
import type { useWorkingTreeChanges } from "./components/WorkingChanges/useWorkingTreeChanges";
import { workingTreeHeadPath } from "./components/WorkingChanges/WorkingTreeFileDiffHelpers";
import type { useFileDiscoveryTargets } from "./useFileDiscoveryTargets";

export function AppDetailsPanel({
	commitGraphRefreshToken,
	fileDiscovery,
	onCommitGraphRefreshTokenChange,
	onPanelChange,
	panel,
	repositoryId,
	workingTreeChanges,
}: {
	commitGraphRefreshToken: number;
	fileDiscovery: ReturnType<typeof useFileDiscoveryTargets>;
	onCommitGraphRefreshTokenChange: Dispatch<SetStateAction<number>>;
	onPanelChange: (panel: DetailsPanelState | null) => void;
	panel: DetailsPanelState | null;
	repositoryId: string | null;
	workingTreeChanges: ReturnType<typeof useWorkingTreeChanges>;
}) {
	return (
		<SlidingDetailsPanel
			contentKey={
				panel?.kind === "commit"
					? `commit:${panel.commitHash}`
					: (panel?.kind ?? "closed")
			}
			isCoveredOnCompact={Boolean(panel?.selectedFile)}
			isOpen={Boolean(panel && repositoryId)}
			onClose={() => onPanelChange(null)}
			title={panelTitle(panel)}
		>
			{panel?.kind === "commit" && repositoryId ? (
				<AppCommitDetailsPanel
					onOpenFileBlame={(file) =>
						fileDiscovery.openBlame(file.path, panel.commitHash)
					}
					onOpenFileHistory={(file) =>
						fileDiscovery.openHistory(file.path, panel.commitHash)
					}
					onPanelChange={onPanelChange}
					panel={panel}
					refreshToken={commitGraphRefreshToken}
					repositoryId={repositoryId}
				/>
			) : null}
			{panel?.kind === "workingChanges" && repositoryId ? (
				<LazySurfaces.WorkingChangesSurface
					changes={workingTreeChanges.changes}
					error={
						workingTreeChanges.status === "error"
							? workingTreeChanges.message
							: null
					}
					isLoading={
						workingTreeChanges.status === "loading" ||
						workingTreeChanges.isReloading
					}
					onCommitSuccess={() => {
						onCommitGraphRefreshTokenChange((token) => token + 1);
						return workingTreeChanges.reload();
					}}
					onOpenFileBlame={(file) =>
						fileDiscovery.openBlame(workingTreeHeadPath(file), null)
					}
					onOpenFileHistory={(file) =>
						fileDiscovery.openHistory(workingTreeHeadPath(file), null)
					}
					onRefresh={() => workingTreeChanges.reload()}
					onSelectFile={(file) =>
						onPanelChange({ kind: "workingChanges", selectedFile: file })
					}
					paging={workingTreeChanges.paging}
					repositoryId={repositoryId}
					totalCount={workingTreeChanges.totalCount}
				/>
			) : null}
		</SlidingDetailsPanel>
	);
}
