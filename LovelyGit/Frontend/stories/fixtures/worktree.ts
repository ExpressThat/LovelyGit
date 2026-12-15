import { fn } from "storybook/test";
import type { WorktreeMutationController } from "@/components/CommitGraph/hooks/useWorktreeMutations";
import type { RepositoryWorktreeItem } from "@/generated/types";
import { sampleRepository } from "../../.storybook/fixtureBridge";
export const worktree: RepositoryWorktreeItem = {
	branchName: "review",
	path: sampleRepository.path ?? "Z:/Work/Harbor",
	detachedHead: null,
	isCurrent: false,
	isLocked: false,
	lockReason: "",
};
export function worktreeController(): WorktreeMutationController {
	return {
		busyPath: null,
		chooseDestination: fn(),
		create: fn(),
		createBranchName: null,
		lockTarget: null,
		manage: fn(),
		mutate: fn(),
		removeTarget: null,
		removalTabId: null,
		removalError: null,
		setCreateBranchName: fn(),
		setLockTarget: fn(),
		setRemoveTarget: fn(),
	};
}
