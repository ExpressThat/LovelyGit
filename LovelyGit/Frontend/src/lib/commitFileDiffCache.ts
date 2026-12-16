import type {
	CommitFileDiffResponse,
	GetCommitFileDiffCommandArguments,
} from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { getCommitFileDiffPayloadWeight } from "./commitFileDiffCacheWeight";
import {
	getCompactDiffPayloadIdentity,
	shareCompactDiffPayloadIdentity,
} from "./compactDiffPayloadIdentity";
import { PendingCommitReads } from "./pendingCommitReads";

const pending = new PendingCommitReads<CommitFileDiffResponse>();
const MAX_ENTRIES = 8;
const MAX_CACHE_WEIGHT = 4_000_000;
const MAX_CACHED_LINE_COUNT = 5_000;
const MAX_CACHED_PAYLOAD_CHARACTERS = 2_000_000;
const cache = new Map<string, CommitFileDiffResponse>();
const oversizedKeys = new Set<string>();
let oversizedIdentity: object | null = null;

export function commitFileDiffCacheKey(
	input: GetCommitFileDiffCommandArguments,
) {
	return [
		input.repositoryId,
		input.commitHash,
		input.comparisonCommitHash ?? "",
		input.parentIndex,
		input.oldPath ?? "",
		input.path,
		input.viewMode,
		input.ignoreWhitespace ? "ignore" : "exact",
	].join("\0");
}

export function loadCommitFileDiff(input: GetCommitFileDiffCommandArguments) {
	const key = commitFileDiffCacheKey(input);
	const cached = getCachedCommitFileDiff(key);
	if (cached) return cached;

	return pending.read(
		key,
		() =>
			sendRequestWithResponse({
				commandType: "GetCommitFileDiff",
				arguments: input,
			}),
		(response) => {
			if (!response) throw new Error("File diff was empty.");
			if (
				response.commitHash?.toLowerCase() !== input.commitHash.toLowerCase() ||
				response.path !== input.path ||
				response.viewMode !== input.viewMode ||
				!Array.isArray(response.lines)
			) {
				throw new Error(
					"The file diff does not match this selection. Retry to reload it.",
				);
			}
			cacheCommitFileDiffViews(
				key,
				(viewMode) => commitFileDiffCacheKey({ ...input, viewMode }),
				response,
			);
		},
	);
}

export function invalidateCommitFileDiffs(repositoryId: string) {
	pending.invalidate(repositoryId);
	const prefix = `${repositoryId}\0`;
	for (const key of cache.keys()) {
		if (key.startsWith(prefix)) deleteCacheEntry(key);
	}
}

export function getCachedCommitFileDiff(key: string) {
	const response = cache.get(key);
	if (!response) return undefined;
	cache.delete(key);
	cache.set(key, response);
	return response;
}

export function cacheCommitFileDiff(
	key: string,
	response: CommitFileDiffResponse,
) {
	deleteCacheEntry(key);
	trackOversizedEntry(key, response);
	cache.set(key, response);
	trimCache();
}

function trimCache() {
	let stats = cachePayloadStats();
	while (
		cache.size > MAX_ENTRIES ||
		(stats.identityCount > 1 && stats.weight > MAX_CACHE_WEIGHT)
	) {
		const oldest = cache.keys().next().value;
		if (!oldest) break;
		deleteCacheEntry(oldest);
		stats = cachePayloadStats();
	}
}

export function cacheCommitFileDiffViews(
	key: string,
	alternateViewKey: (view: CommitFileDiffResponse["viewMode"]) => string,
	response: CommitFileDiffResponse,
) {
	cacheCommitFileDiff(key, response);
	if (
		response.compactLineSchema !== "tuple-v4-delta-refs:gzip-base64:utf-8" ||
		!response.compactSourceBundleGzipBase64
	) {
		return;
	}
	const alternateView: CommitFileDiffResponse = {
		...response,
		viewMode: response.viewMode === "Combined" ? "SideBySide" : "Combined",
	};
	shareCompactDiffPayloadIdentity(response, alternateView);
	cacheCommitFileDiff(alternateViewKey(alternateView.viewMode), alternateView);
}

export function clearCommitFileDiffCache() {
	pending.clear();
	cache.clear();
	oversizedKeys.clear();
	oversizedIdentity = null;
}

function trackOversizedEntry(key: string, response: CommitFileDiffResponse) {
	if (!isOversized(response)) return;
	const identity = getCompactDiffPayloadIdentity(response);
	if (oversizedIdentity && oversizedIdentity !== identity) {
		for (const oversizedKey of oversizedKeys) cache.delete(oversizedKey);
		oversizedKeys.clear();
	}
	oversizedIdentity = identity;
	oversizedKeys.add(key);
}

function deleteCacheEntry(key: string) {
	cache.delete(key);
	if (!oversizedKeys.delete(key)) return;
	if (oversizedKeys.size === 0) oversizedIdentity = null;
}

function isOversized(response: CommitFileDiffResponse) {
	const lineCount = Math.max(
		response.lines?.length ?? 0,
		response.compactLineCount ?? 0,
		response.virtualLineCount ?? 0,
	);
	const payloadCharacters =
		(response.compactLinesGzipBase64?.length ?? 0) +
		(response.compactSourceBundleGzipBase64?.length ?? 0) +
		(response.virtualTextGzipBase64?.length ?? 0);
	return (
		lineCount > MAX_CACHED_LINE_COUNT ||
		payloadCharacters > MAX_CACHED_PAYLOAD_CHARACTERS
	);
}

function cachePayloadStats() {
	const identities = new Set<object>();
	let weight = 0;
	for (const response of cache.values()) {
		const payload = getCommitFileDiffPayloadWeight(response);
		if (identities.has(payload.identity)) continue;
		identities.add(payload.identity);
		weight += payload.weight;
	}
	return { identityCount: identities.size, weight };
}
