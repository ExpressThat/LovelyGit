// @vitest-environment jsdom

import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, expect, it, vi } from "vitest";
import type { WorkingTreeChangesResponse } from "@/generated/types";
import {
	sendRequestWithResponse,
	subscribeToServerEvent,
} from "@/lib/commands";
import { deferred } from "@/test/remoteSync";
import { workingTreeEvent } from "@/test/workingTreeEvent";
import { useWorkingTreeChanges } from "./useWorkingTreeChanges";
import {
	clearWorkingTreeChangesCache,
	getCachedWorkingTreeChanges,
} from "./workingTreeChangesCache";
import {
	clearWorkingTreeSummaryCache,
	getCachedWorkingTreeSummary,
	invalidateWorkingTreeSummary,
} from "./workingTreeSummaryCache";

vi.mock("@/lib/commands", () => ({
	sendRequestWithResponse: vi.fn(),
	subscribeToServerEvent: vi.fn(() => vi.fn()),
}));
const send = vi.mocked(sendRequestWithResponse);
const summary = (totalCount = 1, shouldPreloadChanges = true) => ({
	hasChanges: totalCount > 0,
	isComplete: true,
	shouldPreloadChanges,
	totalCount,
});
function changes(totalCount: number): WorkingTreeChangesResponse {
	return {
		isComplete: true,
		staged: [],
		unstaged: [],
		unmerged: [],
		untracked: [],
		totalCount,
	};
}
const page = (snapshotId: string, group = "Working") => ({
	group,
	snapshotId,
	offset: 0,
	workingCount: 1,
	stagedCount: 1,
	unmergedCount: 0,
	files: [],
});
function setup(enabled = true) {
	return renderHook(({ id, enabled }) => useWorkingTreeChanges(id, enabled), {
		initialProps: { id: "first", enabled },
	});
}
beforeEach(() => {
	clearWorkingTreeSummaryCache();
	clearWorkingTreeChangesCache();
	send.mockReset();
});

it("respects a wide index with few edits during manual reloads and clears paging when the policy changes", async () => {
	send
		.mockResolvedValueOnce(summary(2, false))
		.mockResolvedValueOnce(page("first"))
		.mockResolvedValueOnce(page("first", "Staged"));
	const { result } = setup();
	await waitFor(() => expect(result.current.paging?.snapshotId).toBe("first"));
	expect(getCachedWorkingTreeSummary("first")?.shouldPreloadChanges).toBe(
		false,
	);

	send
		.mockResolvedValueOnce(page("next"))
		.mockResolvedValueOnce(page("next", "Staged"));
	await act(() => result.current.reload());
	expect(result.current.paging?.snapshotId).toBe("next");
	expect(getCachedWorkingTreeSummary("first")?.shouldPreloadChanges).toBe(
		false,
	);
	expect(getCachedWorkingTreeChanges("first")).toBeNull();
	expect(send.mock.calls.map(([command]) => command.commandType)).not.toContain(
		"GetWorkingTreeChanges",
	);

	invalidateWorkingTreeSummary("first");
	send.mockResolvedValueOnce(summary()).mockResolvedValueOnce(changes(1));
	await act(() => result.current.reload());
	expect(result.current.paging).toBeNull();
	expect(result.current.totalCount).toBe(1);
});

it("abandons an old summary without starting another scan after switching tabs", async () => {
	const slow = deferred<ReturnType<typeof summary>>();
	send
		.mockReturnValueOnce(slow.promise)
		.mockResolvedValueOnce(summary(5))
		.mockResolvedValueOnce(changes(5));
	const { result, rerender } = setup();
	rerender({ id: "second", enabled: true });
	await waitFor(() => expect(result.current.totalCount).toBe(5));
	await act(async () => slow.resolve(summary(99)));
	expect(send).toHaveBeenCalledTimes(3);
	expect(getCachedWorkingTreeSummary("first")).toBeNull();
	expect(result.current.totalCount).toBe(5);
});

it("does not let a late background summary replace the foreground policy", async () => {
	const old = deferred<ReturnType<typeof summary>>();
	send
		.mockReturnValueOnce(old.promise)
		.mockResolvedValueOnce(summary(5))
		.mockResolvedValueOnce(changes(5));
	const { result, rerender } = setup(false);
	rerender({ id: "first", enabled: true });
	await waitFor(() => expect(result.current.totalCount).toBe(5));
	await act(async () => old.resolve(summary(99, false)));
	expect(getCachedWorkingTreeSummary("first")).toEqual(summary(5));
	expect(result.current.isDirty).toBe(false);
});

it("does not strand a reopened panel on a cancelled automatic load", async () => {
	const old = deferred<ReturnType<typeof summary>>();
	send.mockReturnValueOnce(old.promise).mockResolvedValue(summary(3));
	const { result, rerender } = setup();
	rerender({ id: "first", enabled: false });
	await waitFor(() => expect(result.current.isSummaryLoaded).toBe(true));
	send.mockReset().mockResolvedValueOnce(changes(3));
	rerender({ id: "first", enabled: true });
	await act(async () => old.resolve(summary(7)));
	await waitFor(() => expect(result.current.status).toBe("loaded"));
	expect(result.current.totalCount).toBe(3);
	expect(getCachedWorkingTreeSummary("first")?.totalCount).toBe(3);
});

it("does not reuse an in-flight manual scan after leaving and returning to a tab", async () => {
	send.mockResolvedValueOnce(summary()).mockResolvedValueOnce(changes(1));
	const { result, rerender } = setup();
	await waitFor(() => expect(result.current.status).toBe("loaded"));
	const oldReload = result.current.reload;
	const old = deferred<WorkingTreeChangesResponse>();
	send.mockReturnValueOnce(old.promise);
	let request!: Promise<void>;
	act(() => {
		request = oldReload();
	});
	send.mockResolvedValueOnce(summary(0));
	rerender({ id: "second", enabled: false });
	send.mockResolvedValueOnce(changes(3));
	rerender({ id: "first", enabled: true });
	let newRequest!: Promise<void>;
	act(() => {
		newRequest = result.current.reload();
	});
	await act(async () => {
		old.resolve(changes(99));
		await request;
		await newRequest;
	});
	expect(result.current.totalCount).toBe(3);
	expect(getCachedWorkingTreeChanges("first")?.totalCount).toBe(3);
	const count = send.mock.calls.length;
	await act(() => oldReload());
	expect(send).toHaveBeenCalledTimes(count);
	expect(result.current.isReloading).toBe(false);
});

it("keeps a wide repository paged after the background count finds just two edits", async () => {
	vi.useFakeTimers();
	try {
		send
			.mockResolvedValueOnce({ ...summary(0, false), isComplete: false })
			.mockResolvedValueOnce(summary(2));
		const { result } = setup(false);
		await act(() => vi.advanceTimersByTimeAsync(2000));
		expect(result.current.totalCount).toBe(2);
		expect(getCachedWorkingTreeSummary("first")).toEqual(summary(2, false));
	} finally {
		vi.useRealTimers();
	}
});

it("reconciles a watcher change during a manual scan without caching the older result", async () => {
	send.mockResolvedValueOnce(summary()).mockResolvedValueOnce(changes(1));
	const { result } = setup();
	await waitFor(() => expect(result.current.totalCount).toBe(1));
	const slow = deferred<WorkingTreeChangesResponse>();
	send
		.mockReturnValueOnce(slow.promise)
		.mockResolvedValueOnce(summary(4))
		.mockResolvedValueOnce(changes(4));
	let manual!: Promise<void>;
	act(() => {
		manual = result.current.reload();
	});
	const notify = vi.mocked(subscribeToServerEvent).mock.calls.at(-1)?.[1];
	if (!notify) throw new Error("Expected watcher");
	act(() => notify(workingTreeEvent("first")));
	await act(async () => {
		await new Promise((resolve) => setTimeout(resolve, 0));
		slow.resolve(changes(99));
		await manual;
	});
	await waitFor(() => expect(result.current.totalCount).toBe(4));
	expect(getCachedWorkingTreeChanges("first")?.totalCount).toBe(4);
	expect(result.current.isDirty).toBe(false);
	expect(result.current.isReloading).toBe(false);
});

it("invalidates the cached list and updates the closed tab count on external changes", async () => {
	send.mockResolvedValueOnce(summary()).mockResolvedValueOnce(changes(1));
	const { result, rerender } = setup();
	await waitFor(() => expect(result.current.totalCount).toBe(1));
	rerender({ id: "first", enabled: false });
	const notify = vi.mocked(subscribeToServerEvent).mock.calls.at(-1)?.[1];
	if (!notify) throw new Error("Expected watcher");
	send.mockResolvedValueOnce(summary(6));
	act(() => notify(workingTreeEvent("first")));
	expect(getCachedWorkingTreeChanges("first")).toBeNull();
	await waitFor(() => expect(result.current.totalCount).toBe(6));
});
