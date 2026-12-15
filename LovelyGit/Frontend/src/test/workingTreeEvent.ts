import type { WorkingTreeChangedNotification } from "@/generated/types";

export function workingTreeEvent(
	repositoryId: string,
): WorkingTreeChangedNotification {
	return { repositoryId, generation: 1, observedChanges: [] };
}
