// @vitest-environment jsdom

import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
	getCachedRepositoryRefs,
	loadRepositoryRefs,
} from "@/lib/repositoryRefsCache";
import { deferred } from "@/test/remoteSync";
import { useCommitSearchRefs } from "./useCommitSearchRefs";

vi.mock("@/lib/repositoryRefsCache", () => ({
	getCachedRepositoryRefs: vi.fn(),
	loadRepositoryRefs: vi.fn(),
}));

describe("useCommitSearchRefs", () => {
	beforeEach(() => vi.clearAllMocks());

	it("reuses cached refs without issuing a request", () => {
		vi.mocked(getCachedRepositoryRefs).mockReturnValue(response());
		const { result } = renderHook(() => useCommitSearchRefs("repo", true));

		expect(result.current.refs[0]?.name).toBe("main");
		expect(loadRepositoryRefs).not.toHaveBeenCalled();
	});

	it("loads lazily and leaves a retryable empty state after failure", async () => {
		vi.mocked(getCachedRepositoryRefs).mockReturnValue(null);
		vi.mocked(loadRepositoryRefs).mockRejectedValue(new Error("read failed"));
		const { result } = renderHook(() => useCommitSearchRefs("repo", true));

		expect(result.current.isLoading).toBe(true);
		await waitFor(() => expect(result.current.isLoading).toBe(false));
		expect(result.current.refs).toEqual([]);
		expect(result.current.loadFailed).toBe(true);
	});
	it("drops suggestions on checkout change and ignores late completions after a cache hit", async () => {
		const pending = deferred<ReturnType<typeof response>>();
		vi.mocked(getCachedRepositoryRefs).mockImplementation((id) =>
			id === "loading" ? null : response(),
		);
		vi.mocked(loadRepositoryRefs).mockReturnValueOnce(pending.promise);
		const { result, rerender } = renderHook(
			(id: string) => useCommitSearchRefs(id, true),
			{ initialProps: "first" },
		);
		expect(result.current.refs[0]?.name).toBe("main");
		rerender("loading");
		expect(result.current).toEqual({
			isLoading: true,
			refs: [],
			loadFailed: false,
		});
		rerender("cached");
		expect(result.current.isLoading).toBe(false);
		await act(async () =>
			pending.reject(new Error("Old checkout unavailable")),
		);
		expect(result.current.refs[0]?.name).toBe("main");
		expect(result.current.loadFailed).toBe(false);
	});

	it("stops loading when disabled and retries after a failed read", async () => {
		vi.mocked(getCachedRepositoryRefs).mockReturnValue(null);
		vi.mocked(loadRepositoryRefs)
			.mockRejectedValueOnce(new Error("Read failed"))
			.mockResolvedValueOnce(response());
		const { result, rerender } = renderHook(
			(enabled: boolean) => useCommitSearchRefs("repo", enabled),
			{ initialProps: true },
		);
		await waitFor(() => expect(result.current.loadFailed).toBe(true));
		rerender(false);
		expect(result.current).toEqual({
			isLoading: false,
			refs: [],
			loadFailed: false,
		});
		rerender(true);
		await waitFor(() => expect(result.current.refs[0]?.name).toBe("main"));
		expect(result.current.isLoading).toBe(false);
		expect(result.current.loadFailed).toBe(false);
	});
});

function response() {
	return {
		branchUpstreams: [],
		compactRefsGzipBase64: null,
		currentBranchName: "main",
		isTagLimitReached: false,
		refs: [
			{
				commitHash: "a".repeat(40),
				kind: "Local" as const,
				name: "main",
				remoteUrl: null,
			},
		],
		remotePrefixes: [],
		stashes: [],
		tagLimit: 500,
		worktrees: [],
	};
}
