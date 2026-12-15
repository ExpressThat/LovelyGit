import type { RemoteSyncStatusResponse } from "@/generated/types";

export function status(
	aheadCount: number,
	behindCount: number,
	branchName = "main",
): RemoteSyncStatusResponse {
	return {
		branchName,
		upstreamName: "origin/main",
		localHash: "local",
		upstreamHash: "remote",
		aheadCount,
		behindCount,
		hasUpstream: true,
		isUpstreamAvailable: true,
		isHistoryPartial: false,
	};
}

export function deferred<T>() {
	let resolve!: (value: T) => void;
	let reject!: (reason?: unknown) => void;
	const promise = new Promise<T>((resolvePromise, rejectPromise) => {
		resolve = resolvePromise;
		reject = rejectPromise;
	});
	return { promise, reject, resolve };
}
