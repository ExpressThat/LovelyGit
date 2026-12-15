// @vitest-environment jsdom

import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
	activateCommitGraphSession,
	currentSessionRepositoryId,
	session,
} from "@/components/CommitGraph/hooks/commitGraphSession";
import {
	getCachedWorkingTreeSummary,
	setCachedWorkingTreeSummary,
} from "@/components/WorkingChanges/workingTreeSummaryCache";
import { sendRequestWithResponse } from "@/lib/commands";
import { requestNativeMessage } from "@/lib/nativeMessaging";
import {
	clearRepositoryRefsCache,
	getCachedRepositoryRefs,
	setCachedRepositoryRefs,
} from "@/lib/repositoryRefsCache";
import { useRepositoryAvailability } from "./useRepositoryAvailability";

vi.mock("@/lib/nativeMessaging", () => ({
	requestNativeMessage: vi.fn(),
	subscribeNativeMessage: vi.fn(() => vi.fn()),
}));

const request = vi.mocked(requestNativeMessage);

function deferredCheck() {
	let resolve!: () => void;
	let reject!: (error: Error) => void;
	const promise = new Promise<void>((accept, fail) => {
		resolve = accept;
		reject = fail;
	});
	return { promise, resolve, reject };
}

describe("saved repository availability", () => {
	beforeEach(() => {
		request.mockReset();
		clearRepositoryRefsCache();
		activateCommitGraphSession(null);
	});

	it("does no work on a new tab and ignores an old check after switching", async () => {
		const old = deferredCheck();
		request
			.mockReturnValueOnce(old.promise as never)
			.mockResolvedValueOnce(undefined);
		const { result, rerender } = renderHook(
			(id: string | null) => useRepositoryAvailability(id),
			{ initialProps: null as string | null },
		);
		expect(request).not.toHaveBeenCalled();
		rerender("lost");
		expect(result.current.readyId).toBeNull();
		rerender("other");
		await waitFor(() => expect(result.current.readyId).toBe("other"));
		await act(async () => old.reject(new Error("Lost drive")));
		expect(result.current.error).toBeNull();
		expect(result.current.readyId).toBe("other");
		expect(request).toHaveBeenCalledTimes(2);
	});

	it("evicts stale graph and summary data, coalesces retries and restores the same tab", async () => {
		const cached = {
			currentBranchName: "old",
			refs: [],
			compactRefsGzipBase64: null,
			branchUpstreams: [],
			isTagLimitReached: false,
			remotePrefixes: [],
			stashes: [],
			tagLimit: 100,
			worktrees: [],
		};
		setCachedRepositoryRefs("lost", cached);
		setCachedRepositoryRefs("other", cached);
		activateCommitGraphSession("lost");
		session.currentBranchName = "old";
		setCachedWorkingTreeSummary("lost", {
			hasChanges: true,
			totalCount: 5,
			isComplete: true,
			shouldPreloadChanges: true,
		});
		const retry = deferredCheck();
		request
			.mockRejectedValueOnce(new Error("Drive offline"))
			.mockReturnValueOnce(retry.promise as never);
		const { result } = renderHook(() => useRepositoryAvailability("lost"));

		await waitFor(() => expect(result.current.error).toBe("Drive offline"));
		expect(result.current.readyId).toBeNull();
		expect(getCachedWorkingTreeSummary("lost")).toBeNull();
		expect(getCachedRepositoryRefs("lost")).toBeNull();
		expect(getCachedRepositoryRefs("other")).toBe(cached);
		expect(currentSessionRepositoryId()).toBeNull();
		expect(request).toHaveBeenCalledExactlyOnceWith(
			"CheckRepositoryAvailability",
			{ knownRepositoryId: "lost" },
			undefined,
		);
		act(() => {
			result.current.retry();
			result.current.retry();
			window.dispatchEvent(new Event("focus"));
		});
		expect(request).toHaveBeenCalledTimes(2);
		expect(result.current.checking).toBe(true);
		await act(async () => retry.resolve());
		expect(result.current.readyId).toBe("lost");
		expect(result.current.error).toBeNull();
		expect(session.currentBranchName).toBeNull();
	});

	it("checks on refocus without interrupting a healthy workspace", async () => {
		const pending = deferredCheck();
		request
			.mockResolvedValueOnce(undefined)
			.mockReturnValueOnce(pending.promise as never)
			.mockResolvedValueOnce(undefined);
		const { result, unmount } = renderHook(() =>
			useRepositoryAvailability("open"),
		);
		await waitFor(() => expect(result.current.readyId).toBe("open"));
		act(() => {
			window.dispatchEvent(new Event("focus"));
		});
		expect(result.current.readyId).toBe("open");
		await act(async () => pending.reject(new Error("Disconnected")));
		expect(result.current.readyId).toBeNull();
		expect(result.current.error).toBe("Disconnected");
		await act(async () => {
			window.dispatchEvent(new Event("focus"));
		});
		expect(result.current.readyId).toBe("open");
		unmount();
		window.dispatchEvent(new Event("focus"));
		expect(request).toHaveBeenCalledTimes(3);
	});

	it("rechecks only the affected active repository and preserves the original error", async () => {
		request.mockResolvedValueOnce(undefined);
		const { result } = renderHook(() => useRepositoryAvailability("open"));
		await waitFor(() => expect(result.current.readyId).toBe("open"));
		request.mockRejectedValueOnce(new Error("Other unavailable"));
		await expect(
			sendRequestWithResponse({
				commandType: "GetRemoteSyncStatus",
				arguments: { repositoryId: "other" },
			}),
		).rejects.toThrow("Other unavailable");
		expect(request).toHaveBeenCalledTimes(2);
		request
			.mockRejectedValueOnce(new Error("Graph failed"))
			.mockRejectedValueOnce(new Error("Metadata missing"));
		await act(async () => {
			await expect(
				sendRequestWithResponse({
					commandType: "CommitGraph",
					arguments: { knownRepositoryId: "open", cursor: null, limit: 128 },
				}),
			).rejects.toThrow("Graph failed");
		});
		expect(result.current.readyId).toBeNull();
		expect(result.current.error).toBe("Metadata missing");
		expect(request).toHaveBeenCalledTimes(4);
	});
});
