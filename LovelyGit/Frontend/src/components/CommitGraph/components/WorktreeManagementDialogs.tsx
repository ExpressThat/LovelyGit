import type { RepositoryRefsResponse } from "@/generated/types";
import type { WorktreeMutationController } from "../hooks/useWorktreeMutations";
import {
	LazyCreateWorktreeDialog,
	LazyLockWorktreeDialog,
	LazyRemoveWorktreeDialog,
} from "./LazyGraphManagementDialogs";

export function WorktreeManagementDialogs({
	controller,
	repositoryRefs,
}: {
	controller: WorktreeMutationController;
	repositoryRefs: RepositoryRefsResponse | null;
}) {
	const worktrees = repositoryRefs?.worktrees ?? [];
	const existingWorktree = controller.createBranchName
		? (worktrees.find(
				(worktree) => worktree.branchName === controller.createBranchName,
			) ?? null)
		: null;
	const lockTarget = controller.lockTarget;
	const removeTarget = controller.removeTarget;
	const branches =
		controller.createBranchName === ""
			? (repositoryRefs?.refs ?? [])
					.filter((ref) => ref.kind === "Local")
					.map((ref) => ref.name)
			: [];
	return (
		<>
			{controller.createBranchName !== null ? (
				<LazyCreateWorktreeDialog
					error={controller.dialogError}
					branchName={controller.createBranchName}
					branches={branches}
					existingWorktree={existingWorktree}
					isBusy={controller.busyPath !== null}
					onChooseDestination={async () =>
						(await controller.chooseDestination())?.path ?? null
					}
					onClose={() => controller.setCreateBranchName(null)}
					onBranchChange={controller.setCreateBranchName}
					onCreate={(path) => void controller.create(path)}
					onOpenExisting={(worktree) => controller.manage("Open", worktree)}
				/>
			) : null}
			{lockTarget ? (
				<LazyLockWorktreeDialog
					error={controller.dialogError}
					isBusy={controller.busyPath !== null}
					onClose={() => controller.setLockTarget(null)}
					onConfirm={(lockReason) =>
						void controller.mutate("Lock", lockTarget, {
							lockReason,
						})
					}
					worktree={lockTarget}
				/>
			) : null}
			{removeTarget ? (
				<LazyRemoveWorktreeDialog
					key={removeTarget.path}
					tabId={controller.removalTabId}
					error={controller.removalError}
					isBusy={controller.busyPath !== null}
					onClose={() => controller.setRemoveTarget(null)}
					onConfirm={(force, confirmedDraft) =>
						void controller.mutate("Remove", removeTarget, {
							force,
							confirmedDraft,
						})
					}
					worktree={removeTarget}
				/>
			) : null}
		</>
	);
}
