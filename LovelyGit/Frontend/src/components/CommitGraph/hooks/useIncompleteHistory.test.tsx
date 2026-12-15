// @vitest-environment jsdom

import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, expect, it, vi } from "vitest";
import type { CommitGraphResponse } from "@/generated/types";
import { graphPage } from "@/test/commitGraphPage";
import { deferred } from "@/test/remoteSync";
import { resetCommitGraphSessionCacheForTests } from "./commitGraphSession";
import { useCommitGraphData } from "./useCommitGraphData";

const request = vi.hoisted(() => vi.fn());
vi.mock("@/lib/commands", () => ({
	sendRequestWithResponse: request,
	subscribeToServerEvent: () => () => {},
}));
vi.mock("@/lib/settings/settingsStore", () => ({ useSetting: () => "repo" }));

const missing = "deaf".repeat(10);
beforeEach(() => {
	resetCommitGraphSessionCacheForTests();
	request.mockReset().mockRejectedValue(new Error("Unexpected request"));
});

it("keeps readable pages available and rechecks from the start when the missing object returns", async () => {
	const repaired = deferred<CommitGraphResponse>();
	request
		.mockResolvedValueOnce({
			...graphPage(0, 128, true),
			unavailableCommitHash: missing,
		})
		.mockResolvedValueOnce({
			...graphPage(128, 2, false),
			unavailableCommitHash: missing,
		})
		.mockReturnValueOnce(repaired.promise);
	const { result } = renderHook(() => useCommitGraphData());
	await waitFor(() => expect(result.current.rows).toHaveLength(128));
	expect(result.current.unavailableCommitHash).toBe(missing);
	expect(result.current.error).toBeNull();
	act(() => result.current.ensureRangeLoaded(95, 110));
	await waitFor(() => expect(result.current.rows).toHaveLength(130));
	expect(result.current.unavailableCommitHash).toBe(missing);
	act(() => result.current.ensureRangeLoaded(0, 25));
	act(() => result.current.retry());
	expect(result.current.isRetrying).toBe(true);
	expect(result.current.rows).toHaveLength(130);
	expect(request.mock.calls.map(([input]) => input.arguments.cursor)).toEqual([
		null,
		"128",
		null,
	]);
	act(() => result.current.retry());
	expect(request).toHaveBeenCalledTimes(3);
	await act(async () => repaired.resolve(graphPage(0, 3, false)));
	expect(result.current.rows).toHaveLength(3);
	expect(result.current.unavailableCommitHash).toBeNull();
	expect(result.current.isRetrying).toBe(false);
});

it("can retry an entirely unreadable graph after another failed read without auto-looping", async () => {
	const failed = { ...graphPage(0, 0, false), unavailableCommitHash: missing };
	request
		.mockResolvedValueOnce(failed)
		.mockResolvedValueOnce(failed)
		.mockResolvedValueOnce(graphPage(0, 1, false));
	const { result } = renderHook(() => useCommitGraphData());
	await waitFor(() => expect(result.current.isInitialLoading).toBe(false));
	expect(result.current.unavailableCommitHash).toBe(missing);
	act(() => result.current.ensureRangeLoaded(0, 50));
	expect(request).toHaveBeenCalledOnce();
	await act(async () => result.current.retry());
	expect(result.current.unavailableCommitHash).toBe(missing);
	expect(result.current.isRetrying).toBe(false);
	expect(request).toHaveBeenCalledTimes(2);
	await act(async () => result.current.retry());
	expect(result.current.rows).toHaveLength(1);
	expect(result.current.unavailableCommitHash).toBeNull();
});
