// @vitest-environment jsdom

import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { CommitGraphResponse } from "@/generated/types";
import { graphPage } from "@/test/commitGraphPage";
import { deferred } from "@/test/remoteSync";
import { resetCommitGraphSessionCacheForTests } from "./commitGraphSession";
import { useCommitGraphData } from "./useCommitGraphData";

const mocks = vi.hoisted(() => ({
	repositoryId: "first" as string | null,
	request: vi.fn(),
}));
vi.mock("@/lib/commands", () => ({
	sendRequestWithResponse: mocks.request,
	subscribeToServerEvent: () => () => {},
}));
vi.mock("@/lib/settings/settingsStore", () => ({
	useSetting: () => mocks.repositoryId,
}));

beforeEach(() => {
	resetCommitGraphSessionCacheForTests();
	mocks.repositoryId = "first";
	mocks.request.mockReset().mockRejectedValue(new Error("Unexpected retry"));
});

describe("commit graph recovery", () => {
	it("stops after an absent response and only retries on request", async () => {
		mocks.request.mockResolvedValueOnce(undefined);
		const { result } = renderHook(() => useCommitGraphData());
		await waitFor(() => expect(result.current.error).toMatch(/no response/i));
		expect(result.current.rows).toEqual([]);
		expect(result.current.isInitialLoading).toBe(false);
		act(() => result.current.ensureRangeLoaded(0, 36));
		expect(mocks.request).toHaveBeenCalledOnce();

		mocks.request.mockResolvedValueOnce(graphPage(0, 1, false));
		act(() => result.current.retry());
		await waitFor(() => expect(result.current.rows).toHaveLength(1));
		expect(result.current.error).toBeNull();
		expect(mocks.request).toHaveBeenCalledTimes(2);
	});

	it("preserves the last good page and cursor through failed and overlapping retries", async () => {
		const retry = deferred<CommitGraphResponse>();
		const page = graphPage(0, 128, true);
		page.rows[0].commit.refs = [
			{ kind: "Local", name: "trunk", remoteUrl: null },
		];
		mocks.request
			.mockResolvedValueOnce(page)
			.mockRejectedValueOnce(new Error("Drive offline"))
			.mockReturnValueOnce(retry.promise)
			.mockResolvedValueOnce(graphPage(128, 1, false));
		const { result } = renderHook(() => useCommitGraphData());
		await waitFor(() => expect(result.current.rows).toHaveLength(128));
		const first = result.current.rows[0];
		act(() => result.current.ensureRangeLoaded(100, 126));
		await waitFor(() => expect(result.current.error).toBe("Drive offline"));
		act(() => result.current.ensureRangeLoaded(0, 30));
		expect(mocks.request).toHaveBeenCalledTimes(2);
		act(() => {
			result.current.retry();
			result.current.retry();
		});
		expect(result.current.isRetrying).toBe(true);
		expect(mocks.request).toHaveBeenCalledTimes(3);
		await act(async () => retry.reject(new Error("Still disconnected")));
		expect(result.current.isRetrying).toBe(false);
		expect(result.current.error).toBe("Still disconnected");
		expect(result.current.rows[0]).toBe(first);
		expect(result.current.refRowsByHash.get(page.rows[0].commit.hash)).toBe(
			first,
		);
		act(() => result.current.retry());
		await waitFor(() => expect(result.current.rows).toHaveLength(129));
		expect(result.current.error).toBeNull();
		expect(result.current.isRetrying).toBe(false);
		expect(
			mocks.request.mock.calls.map(([request]) => request.arguments.cursor),
		).toEqual([null, "128", "128", "128"]);
	});

	it.each([
		"missing cursor",
		"same cursor",
		"duplicate row",
		"gap",
	] as const)("rejects a %s before modifying the visible history", async (problem) => {
		const bad = graphPage(128, 1, true);
		if (problem === "missing cursor") bad.nextCursor = null;
		if (problem === "same cursor") bad.nextCursor = "128";
		if (problem === "duplicate row") bad.rows[0].rowIndex = 0;
		if (problem === "gap") bad.rows[0].rowIndex = 9999;
		mocks.request
			.mockResolvedValueOnce(graphPage(0, 128, true))
			.mockResolvedValueOnce(bad);
		const { result } = renderHook(() => useCommitGraphData());
		await waitFor(() => expect(result.current.rows).toHaveLength(128));
		act(() => result.current.ensureRangeLoaded(100, 127));
		await waitFor(() =>
			expect(result.current.error).toMatch(/invalid history page/i),
		);
		expect(result.current.rows).toHaveLength(128);
		expect(result.current.rows[0]?.commit.message).toBe("Commit 0");
		expect(mocks.request).toHaveBeenCalledTimes(2);
	});

	it.each([
		"switch",
		"refresh",
		"close",
	] as const)("discards a delayed failure after %s", async (action) => {
		const old = deferred<CommitGraphResponse>();
		mocks.request
			.mockReturnValueOnce(old.promise)
			.mockResolvedValueOnce(graphPage(0, 2, false));
		const { result, rerender } = renderHook(
			(token: number) => useCommitGraphData(token),
			{ initialProps: 0 },
		);
		if (action === "switch") mocks.repositoryId = "second";
		if (action === "close") mocks.repositoryId = null;
		rerender(1);
		await act(async () => old.reject(new Error("Previous tab timed out")));
		expect(result.current.error).toBeNull();
		expect(result.current.rows).toHaveLength(action === "close" ? 0 : 2);
		expect(result.current.isInitialLoading).toBe(false);
	});

	it("remounts while a page is outstanding and ignores the abandoned reply", async () => {
		const old = deferred<CommitGraphResponse>();
		mocks.request
			.mockReturnValueOnce(old.promise)
			.mockResolvedValueOnce(graphPage(0, 2, false));
		renderHook(() => useCommitGraphData()).unmount();
		const { result } = renderHook(() => useCommitGraphData());
		await act(async () => old.resolve(graphPage(0, 10, false)));
		expect(result.current.rows).toHaveLength(2);
		expect(result.current.isInitialLoading).toBe(false);
	});

	it("a fresh snapshot replaces the cached ref index and honors the visible range", async () => {
		const page = graphPage(0, 128, true);
		page.rows[0].commit.refs = [
			{ kind: "Local", name: "old", remoteUrl: null },
		];
		mocks.request
			.mockResolvedValueOnce(page)
			.mockResolvedValueOnce(graphPage(128, 128, false))
			.mockResolvedValueOnce(graphPage(0, 128, true))
			.mockResolvedValueOnce(graphPage(128, 3, false));
		const { result, rerender } = renderHook(
			(token: number) => useCommitGraphData(token),
			{ initialProps: 0 },
		);
		await waitFor(() => expect(result.current.rows).toHaveLength(128));
		act(() => result.current.ensureRangeLoaded(100, 130));
		await waitFor(() => expect(result.current.rows).toHaveLength(256));
		rerender(1);
		act(() => result.current.ensureRangeLoaded(100, 130));
		await waitFor(() => expect(result.current.rows).toHaveLength(131));
		expect(result.current.refRowsByHash.size).toBe(0);
	});

	it("stops background activity after a failed request with a queued range", async () => {
		const pending = deferred<CommitGraphResponse>();
		mocks.request
			.mockReturnValueOnce(pending.promise)
			.mockResolvedValueOnce(graphPage(0, 1, false));
		const { result, rerender } = renderHook(
			(token: number) => useCommitGraphData(token),
			{ initialProps: 0 },
		);
		act(() => result.current.ensureRangeLoaded(90, 120));
		await act(async () => pending.reject(new Error("")));
		expect(result.current.error).toBe("Failed to load commit graph");
		expect(mocks.request).toHaveBeenCalledOnce();
		rerender(1);
		await waitFor(() => expect(result.current.rows).toHaveLength(1));
		expect(result.current.error).toBeNull();
		expect(mocks.request).toHaveBeenCalledTimes(2);
	});

	it("keeps the first failure out of a later visit to the same repository", async () => {
		const abandoned = deferred<CommitGraphResponse>();
		const fresh = deferred<CommitGraphResponse>();
		mocks.request
			.mockResolvedValueOnce(graphPage(0, 0, false))
			.mockReturnValueOnce(abandoned.promise)
			.mockResolvedValueOnce(graphPage(0, 0, false))
			.mockReturnValueOnce(fresh.promise);
		const { result, rerender } = renderHook(
			(token: number) => useCommitGraphData(token),
			{ initialProps: 0 },
		);
		await waitFor(() => expect(result.current.isInitialLoading).toBe(false));
		rerender(1);
		mocks.repositoryId = "other";
		rerender(1);
		mocks.repositoryId = "first";
		rerender(1);
		await act(async () => abandoned.reject(new Error("stale")));
		expect(result.current.error).toBeNull();
		expect(result.current.isInitialLoading).toBe(true);
		await act(async () => fresh.resolve(graphPage(0, 1, false)));
		expect(result.current.rows).toHaveLength(1);
		expect(result.current.isInitialLoading).toBe(false);
	});

	it("refreshes just the visible range after returning to the top of a long history", async () => {
		mocks.request.mockImplementation(({ arguments: { cursor } }) =>
			Promise.resolve(graphPage(Number(cursor), 128, true)),
		);
		const { result, rerender } = renderHook(
			(token: number) => useCommitGraphData(token),
			{ initialProps: 0 },
		);
		await waitFor(() => expect(result.current.rows).toHaveLength(128));
		act(() => result.current.ensureRangeLoaded(500, 520));
		await waitFor(() => expect(result.current.rows).toHaveLength(640));
		act(() => result.current.ensureRangeLoaded(0, 30));
		mocks.request.mockClear();
		await act(async () => rerender(1));
		expect(mocks.request).toHaveBeenCalledOnce();
		expect(result.current.rows).toHaveLength(128);
		expect(result.current.error).toBeNull();
	});
});
