import { subscribeToServerEvent } from "@/lib/commands";
import type { NativeResponseBodies } from "@/lib/nativeMessaging/types";

type RepositoryEvent =
	| "CommitGraphChanged"
	| "WorkingTreeChanged"
	| "WorktreesChanged"
	| "RepositoryLocationChanged";

// A native event can already be in transit when the tab changes.
export function subscribeToRepositoryEvent<T extends RepositoryEvent>(
	repositoryId: string | null,
	eventName: T,
	listener: (event: NativeResponseBodies[T]) => void,
) {
	if (!repositoryId) return () => {};
	return subscribeToServerEvent(eventName, (event) => {
		if (event.repositoryId === repositoryId) listener(event);
	});
}
