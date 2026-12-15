import { fn } from "storybook/test";
import type { WorktreeMutationController } from "@/components/CommitGraph/hooks/useWorktreeMutations";
import type { RepositoryWorktreeItem } from "@/generated/types";
import { sampleRepository } from "../../.storybook/fixtureBridge";
export const worktree: RepositoryWorktreeItem = {
	branchName: "review",
	path: sampleRepository.path ?? "Z:/Work/Harbor",
	detachedHead: null,
	isMain: false,
	isCurrent: false,
	isLocked: false,
	lockReason: "",
};
export const primaryWorktree: RepositoryWorktreeItem = {
	...worktree,
	branchName: "trunk",
	path: "Z:/Work/Team/Projects/Repositories/Harbor/Original checkout",
	isMain: true,
};

export function worktreeController(): WorktreeMutationController {
	return {
		busyPath: null,
		dialogError: null,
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
