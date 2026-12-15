// @vitest-environment jsdom

import { act, renderHook } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import type {
	RepositoryRefsResponse,
	WorktreesChangedNotification,
} from "@/generated/types";
import {
	sendRequestWithResponse,
	subscribeToServerEvent,
} from "@/lib/commands";
import {
	clearRepositoryRefsCache,
	getCachedRepositoryRefs,
	setCachedRepositoryRefs,
} from "@/lib/repositoryRefsCache";
import { useRepositoryRefs } from "./useRepositoryRefs";

vi.mock("@/lib/commands", () => ({
	sendRequestWithResponse: vi.fn(),
	subscribeToServerEvent: vi.fn(),
}));

const current = {
	branchName: "main",
	detachedHead: null,
	isCurrent: true,
	isLocked: false,
	isMain: true,
	lockReason: "",
	path: "C:/main",
};
const portable = {
	...current,
	branchName: "review",
	isCurrent: false,
	isMain: false,
	isLocked: true,
	lockReason: "Portable drive",
	path: "C:/review",
};
const refs: RepositoryRefsResponse = {
	currentBranchName: "main",
	worktrees: [current],
	branchUpstreams: [],
	compactRefsGzipBase64: null,
	isTagLimitReached: false,
	refs: [],
	remotePrefixes: ["origin"],
	stashes: [],
	tagLimit: 500,
};

function watch() {
	const listeners = new Set<(event: WorktreesChangedNotification) => void>();
	vi.mocked(subscribeToServerEvent).mockImplementation((name, callback) => {
		if (name !== "WorktreesChanged") return () => {};
		const listener = callback as (event: WorktreesChangedNotification) => void;
		listeners.add(listener);
		return () => listeners.delete(listener);
	});
	const hook = renderHook((id) => useRepositoryRefs(id, 0), {
		initialProps: "a",
	});
	return {
		...hook,
		listeners,
		deliver: (repositoryId: string, worktrees = [current, portable]) =>
			act(() => {
				for (const listener of listeners) listener({ repositoryId, worktrees });
			}),
	};
}

afterEach(() => {
	clearRepositoryRefsCache();
	vi.resetAllMocks();
});

it("refreshes only the active worktrees, keeping refs and other tabs intact", () => {
	setCachedRepositoryRefs("a", refs);
	setCachedRepositoryRefs("b", refs);
	const { result, deliver, rerender, listeners, unmount } = watch();
	deliver("b");
	expect(result.current.refs).toBe(refs);
	deliver("a");
	expect(result.current.refs?.worktrees).toEqual([current, portable]);
	expect(result.current.refs?.remotePrefixes).toBe(refs.remotePrefixes);
	expect(getCachedRepositoryRefs("a")).toEqual(result.current.refs);
	expect(getCachedRepositoryRefs("b")).toBe(refs);
	rerender("b");
	deliver("a", [current]);
	expect(result.current.refs).toBe(refs);
	expect(getCachedRepositoryRefs("a")?.worktrees).toEqual([current, portable]);
	deliver("b");
	deliver("b", [current]);
	expect(result.current.refs?.worktrees).toEqual([current]);
	expect(sendRequestWithResponse).not.toHaveBeenCalled();
	unmount();
	expect(listeners.size).toBe(0);
});

it("keeps a newer worktree snapshot when an older full read finishes last", async () => {
	let resolve!: (response: RepositoryRefsResponse) => void;
	const pending = new Promise<RepositoryRefsResponse>((done) => {
		resolve = done;
	});
	vi.mocked(sendRequestWithResponse).mockReturnValue(pending);
	const { result, deliver } = watch();
	expect(result.current.status).toBe("loading");
	deliver("a");
	await act(async () => resolve(refs));
	expect(result.current.status).toBe("loaded");
	expect(result.current.refs?.worktrees).toEqual([current, portable]);
	expect(getCachedRepositoryRefs("a")).toEqual(result.current.refs);
	expect(sendRequestWithResponse).toHaveBeenCalledOnce();
});
