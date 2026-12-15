import type { KnownGitRepository } from "@/generated/types";
import type { NativeRequestBodies } from "@/lib/nativeMessaging/types";

export function manageWorktree(
	body: unknown,
	sampleRepository: KnownGitRepository,
) {
	const args = body as NativeRequestBodies["ManageWorktree"];
	if (args.action === "Lock" && args.worktreePath === sampleRepository.path) {
		if (args.lockReason === "Away")
			throw new Error("Reconnect the saved folder.");
		return null;
	}
	if (
		args.action !== "Remove" ||
		args.worktreePath !== sampleRepository.path ||
		args.expectedWorktreeId !== sampleRepository.id ||
		args.expectedWorktreeHead !== "ref: refs/heads/review"
	)
		throw new Error("Unexpected worktree or saved repository.");
	if (!args.force) throw new Error("The worktree contains changes.");
	return sampleRepository;
}
