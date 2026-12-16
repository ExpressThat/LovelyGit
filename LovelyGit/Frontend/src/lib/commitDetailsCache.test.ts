import { beforeEach, describe, expect, it, vi } from "vitest";
import type { CommitDetailsResponse } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { deferred } from "@/test/remoteSync";
import {
	clearCommitDetailsCache,
	getCachedCommitDetails,
	loadCommitDetails,
} from "./commitDetailsCache";
import { invalidateRepositoryView } from "./invalidateRepositoryView";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));

const send = vi.mocked(sendRequestWithResponse);

describe("commitDetailsCache", () => {
	beforeEach(() => {
		clearCommitDetailsCache();
		send.mockReset();
	});

	it("shares in-flight and completed detail reads", async () => {
		const value = details(1);
		let complete: (response: CommitDetailsResponse) => void = () => undefined;
		send.mockReturnValueOnce(new Promise((resolve) => (complete = resolve)));

		const first = loadCommitDetails("repo", "hash", 0);
		const second = loadCommitDetails("repo", "hash", 0);
		expect(send).toHaveBeenCalledTimes(1);
		complete(value);

		await expect(first).resolves.toBe(value);
		await expect(second).resolves.toBe(value);
		await expect(loadCommitDetails("repo", "hash", 0)).resolves.toBe(value);
		expect(send).toHaveBeenCalledTimes(1);
	});

	it("exposes only completed responses with repository and parent isolation", async () => {
		let complete: (response: CommitDetailsResponse) => void = () => undefined;
		send.mockReturnValueOnce(new Promise((resolve) => (complete = resolve)));
		const pending = loadCommitDetails("repo", "hash", 1);
		expect(getCachedCommitDetails("repo", "hash", 1)).toBeUndefined();

		const value = details(2);
		complete(value);
		await pending;
		expect(getCachedCommitDetails("repo", "hash", 1)).toBe(value);
		expect(getCachedCommitDetails("other", "hash", 1)).toBeUndefined();
		expect(getCachedCommitDetails("repo", "hash", 0)).toBeUndefined();
	});

	it("retires only the disconnected checkout, including pending details", async () => {
		const old = details(101);
		const current = details(2);
		const stale = deferred<CommitDetailsResponse>();
		send
			.mockResolvedValueOnce(old)
			.mockResolvedValueOnce(current)
			.mockReturnValueOnce(stale.promise)
			.mockResolvedValue(current);
		await loadCommitDetails("repo", "a", 1);
		await loadCommitDetails("repo-2", "a", 1);
		const pending = loadCommitDetails("repo", "b", 0);
		invalidateRepositoryView("repo");
		expect(getCachedCommitDetails("repo", "a", 1)).toBeUndefined();
		expect(getCachedCommitDetails("repo-2", "a", 1)).toBe(current);
		const replacement = loadCommitDetails("repo", "b", 0);
		stale.resolve(old);
		await expect(pending).rejects.toThrow(/repository changed/i);
		await expect(replacement).resolves.toBe(current);
		expect(getCachedCommitDetails("repo", "b", 0)).toBe(current);
		expect(send).toHaveBeenCalledTimes(4);
	});

	it("does not keep metadata-only fallback after missing objects return", async () => {
		const partial = {
			...details(1),
			hasUnavailableObjects: true,
			hasLineStats: false,
		};
		const complete = details(2);
		send.mockResolvedValueOnce(partial).mockResolvedValueOnce(complete);
		await expect(loadCommitDetails("repo", "hash", 0)).resolves.toBe(partial);
		expect(getCachedCommitDetails("repo", "hash", 0)).toBeUndefined();
		await expect(loadCommitDetails("repo", "hash", 0)).resolves.toBe(complete);
		expect(getCachedCommitDetails("repo", "hash", 0)).toBe(complete);
	});

	it("retains one oversized response for instant selection", async () => {
		send.mockResolvedValue(details(101));

		await loadCommitDetails("repo", "large-a", 0);
		await loadCommitDetails("repo", "large-a", 0);
		expect(send).toHaveBeenCalledTimes(1);

		await loadCommitDetails("repo", "large-b", 0);
		await loadCommitDetails("repo", "large-b", 0);
		expect(send).toHaveBeenCalledTimes(2);

		await loadCommitDetails("repo", "large-a", 0);
		expect(send).toHaveBeenCalledTimes(3);
	});

	it("clears failures so selection can retry", async () => {
		send
			.mockRejectedValueOnce(new Error("failed"))
			.mockResolvedValueOnce(details(1));

		await expect(loadCommitDetails("repo", "hash", 0)).rejects.toThrow(
			"failed",
		);
		await expect(loadCommitDetails("repo", "hash", 0)).resolves.toEqual(
			details(1),
		);
	});
});

function details(fileCount: number): CommitDetailsResponse {
	return {
		author: "Ada",
		body: "",
		changedFiles: Array.from({ length: fileCount }, (_, index) => ({
			additions: 1,
			deletions: 0,
			isBinary: false,
			oldPath: null,
			path: `${index}.txt`,
			status: "A",
		})),
		date: 1,
		email: "ada@example.test",
		hash: "a".repeat(40),
		hasLineStats: true,
		hasUnavailableObjects: false,
		message: "Commit",
		parents: [],
		signatureKind: "None",
		stats: { additions: fileCount, deletions: 0 },
		subject: "Commit",
	};
}
