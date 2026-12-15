// @vitest-environment jsdom

import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { RepositoryRefsResponse } from "@/generated/types";
import { subscribeToServerEvent } from "@/lib/commands";
import {
	getCachedRepositoryRefs,
	loadRepositoryRefs,
	setCachedRepositoryRefs,
} from "@/lib/repositoryRefsCache";
import {
	CACHED_REFS_REFRESH_DELAY_MS,
	useRepositoryRefs,
} from "./useRepositoryRefs";

vi.mock("@/lib/commands", () => ({
	subscribeToServerEvent: vi.fn(() => vi.fn()),
}));
vi.mock("@/lib/repositoryRefsCache", () => ({
	getCachedRepositoryRefs: vi.fn(),
	loadRepositoryRefs: vi.fn(),
	setCachedRepositoryRefs: vi.fn(),
}));

const getCached = vi.mocked(getCachedRepositoryRefs);
const load = vi.mocked(loadRepositoryRefs);
const setCached = vi.mocked(setCachedRepositoryRefs);
const subscribe = vi.mocked(subscribeToServerEvent);

describe("useRepositoryRefs", () => {
	beforeEach(() => {
		vi.useFakeTimers();
		getCached.mockReset();
		load.mockReset();
		subscribe.mockClear();
	});

	afterEach(() => vi.useRealTimers());

	it("loads uncached refs immediately", async () => {
		getCached.mockReturnValue(null);
		load.mockResolvedValue(refs("main"));
		const { result } = renderHook(() => useRepositoryRefs("repo", 0));

		expect(load).toHaveBeenCalledWith("repo", true);
		await flushPromises();
		expect(result.current.status).toBe("loaded");
		expect(result.current.refs?.currentBranchName).toBe("main");
	});

	it("shows cached refs immediately and defers revalidation", async () => {
		getCached.mockReturnValue(refs("cached"));
		load.mockResolvedValue(refs("fresh"));
		const { result } = renderHook(() => useRepositoryRefs("repo", 0));

		expect(result.current.refs?.currentBranchName).toBe("cached");
		expect(load).not.toHaveBeenCalled();
		act(() => vi.advanceTimersByTime(CACHED_REFS_REFRESH_DELAY_MS - 1));
		expect(load).not.toHaveBeenCalled();
		act(() => vi.advanceTimersByTime(1));
		await flushPromises();

		expect(load).toHaveBeenCalledWith("repo", true);
		expect(result.current.refs?.currentBranchName).toBe("fresh");
	});

	it("does not start an expensive refs read for an abandoned tab", () => {
		getCached.mockImplementation((repositoryId) => refs(repositoryId));
		load.mockResolvedValue(refs("fresh"));
		const { rerender } = renderHook(
			({ repositoryId }) => useRepositoryRefs(repositoryId, 0),
			{ initialProps: { repositoryId: "repo-a" } },
		);

		rerender({ repositoryId: "repo-b" });
		act(() => vi.advanceTimersByTime(CACHED_REFS_REFRESH_DELAY_MS - 1));
		expect(load).not.toHaveBeenCalled();
		act(() => vi.advanceTimersByTime(CACHED_REFS_REFRESH_DELAY_MS));

		expect(load).toHaveBeenCalledOnce();
		expect(load).toHaveBeenCalledWith("repo-b", true);
	});

	it("refreshes immediately after a graph invalidation", () => {
		let graphChanged:
			| ((event: { repositoryId: string; generation: number }) => void)
			| undefined;
		subscribe.mockImplementation((event, listener) => {
			if (event === "CommitGraphChanged")
				graphChanged = listener as typeof graphChanged;
			return vi.fn();
		});
		getCached.mockReturnValue(refs("cached"));
		load.mockResolvedValue(refs("fresh"));
		renderHook(() => useRepositoryRefs("repo", 0));

		act(() => graphChanged?.({ repositoryId: "other", generation: 1 }));
		expect(load).not.toHaveBeenCalled();
		act(() => graphChanged?.({ repositoryId: "repo", generation: 2 }));

		expect(load).toHaveBeenCalledOnce();
		expect(load).toHaveBeenCalledWith("repo", true);
		act(() => vi.advanceTimersByTime(CACHED_REFS_REFRESH_DELAY_MS));
		expect(load).toHaveBeenCalledOnce();
	});

	it("can retry after a failed read", async () => {
		getCached.mockReturnValue(null);
		load
			.mockRejectedValueOnce(new Error("refs failed"))
			.mockResolvedValueOnce(refs("retry"));
		const { result } = renderHook(() => useRepositoryRefs("repo", 0));
		await flushPromises();
		expect(result.current.status).toBe("error");

		act(() => result.current.refresh());
		expect(result.current).toMatchObject({
			status: "loading",
			message: "refs failed",
		});
		await flushPromises();

		expect(result.current.status).toBe("loaded");
		expect(result.current.refs?.currentBranchName).toBe("retry");
	});

	it("updates one worktree lock in state and the shared cache", () => {
		const response = refs("main");
		response.worktrees = [worktree("C:/one"), worktree("C:/two")];
		getCached.mockReturnValue(response);
		const { result } = renderHook(() => useRepositoryRefs("repo", 0));

		act(() =>
			result.current.updateWorktreeLock("C:/two", true, "External drive"),
		);

		expect(result.current.refs?.worktrees[0]).toBe(response.worktrees[0]);
		expect(result.current.refs?.worktrees[1]).toEqual({
			...response.worktrees[1],
			isLocked: true,
			lockReason: "External drive",
		});
		expect(setCached).toHaveBeenCalledWith("repo", result.current.refs);
	});

	it("removes only the completed worktree from state and cache", () => {
		const response = refs("main");
		response.worktrees = [worktree("C:/one"), worktree("C:/two")];
		getCached.mockReturnValue(response);
		const { result } = renderHook(() => useRepositoryRefs("repo", 0));

		act(() => result.current.removeWorktree("C:/one"));

		expect(result.current.refs?.worktrees).toEqual([response.worktrees[1]]);
		expect(setCached).toHaveBeenCalledWith("repo", result.current.refs);
	});

	it("reconciles a local branch in state and cache without reloading refs", () => {
		const response = refs("main");
		response.refs = [
			{ commitHash: "abc", kind: "Local", name: "main", remoteUrl: null },
			{
				commitHash: "def",
				kind: "Remote",
				name: "origin/main",
				remoteUrl: null,
			},
		];
		response.branchUpstreams = [
			{ branchName: "main", upstreamName: "origin/main" },
		];
		getCached.mockReturnValue(response);
		const { result } = renderHook(() => useRepositoryRefs("repo", 0));

		act(() => result.current.updateLocalBranch("main", "trunk"));

		expect(result.current.refs?.currentBranchName).toBe("trunk");
		expect(result.current.refs?.refs.map((ref) => ref.name)).toEqual([
			"trunk",
			"origin/main",
		]);
		expect(result.current.refs?.branchUpstreams[0]?.branchName).toBe("trunk");
		expect(setCached).toHaveBeenCalledWith("repo", result.current.refs);
		expect(load).not.toHaveBeenCalled();
	});
});

async function flushPromises() {
	await act(async () => Promise.resolve());
}

function refs(branch: string): RepositoryRefsResponse {
	return {
		branchUpstreams: [],
		compactRefsGzipBase64: null,
		currentBranchName: branch,
		isTagLimitReached: false,
		refs: [],
		remotePrefixes: [],
		stashes: [],
		tagLimit: 500,
		worktrees: [],
	};
}

function worktree(path: string) {
	return {
		branchName: null,
		detachedHead: null,
		isMain: false,
		isCurrent: false,
		isLocked: false,
		lockReason: "",
		path,
	};
}
