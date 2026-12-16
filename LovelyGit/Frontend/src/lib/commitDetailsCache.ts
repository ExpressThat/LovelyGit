import type { CommitDetailsResponse } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { PendingCommitReads } from "./pendingCommitReads";

const pending = new PendingCommitReads<CommitDetailsResponse>();
const MAX_CACHED_DETAILS = 8;
const MAX_CACHED_CHANGED_FILES = 100;
const entries = new Map<string, CommitDetailsResponse>();
let oversizedKey: string | null = null;

export function loadCommitDetails(
	repositoryId: string,
	commitHash: string,
	parentIndex: number,
) {
	const key = cacheKey(repositoryId, commitHash, parentIndex);
	const cached = entries.get(key);
	if (cached) return Promise.resolve(cached);
	return pending.read(
		key,
		() =>
			sendRequestWithResponse({
				commandType: "GetCommitDetails",
				arguments: { commitHash, parentIndex, repositoryId },
			}),
		(response) => {
			if (response.hasUnavailableObjects) return;
			if (response.changedFiles.length > MAX_CACHED_CHANGED_FILES) {
				if (oversizedKey && oversizedKey !== key) deleteEntry(oversizedKey);
				oversizedKey = key;
			}
			setEntry(key, response);
		},
	);
}

export function getCachedCommitDetails(
	repositoryId: string,
	commitHash: string,
	parentIndex: number,
) {
	return entries.get(cacheKey(repositoryId, commitHash, parentIndex));
}

export async function prefetchCommitDetails(
	repositoryId: string,
	commitHash: string,
) {
	try {
		await loadCommitDetails(repositoryId, commitHash, 0);
	} catch {
		// Selection surfaces the actionable error if the user opens this commit.
	}
}

export function invalidateCommitDetails(repositoryId: string) {
	pending.invalidate(repositoryId);
	const prefix = `${repositoryId}\0`;
	for (const key of entries.keys()) {
		if (key.startsWith(prefix)) deleteEntry(key);
	}
}

export function clearCommitDetailsCache() {
	pending.clear();
	entries.clear();
	oversizedKey = null;
}

function setEntry(key: string, entry: CommitDetailsResponse) {
	entries.delete(key);
	entries.set(key, entry);
	while (entries.size > MAX_CACHED_DETAILS) {
		const oldest = entries.keys().next().value;
		if (oldest === undefined) break;
		deleteEntry(oldest);
	}
}

function deleteEntry(key: string) {
	entries.delete(key);
	if (oversizedKey === key) oversizedKey = null;
}

function cacheKey(
	repositoryId: string,
	commitHash: string,
	parentIndex: number,
) {
	return `${repositoryId}\0${commitHash}:${parentIndex}`;
}
