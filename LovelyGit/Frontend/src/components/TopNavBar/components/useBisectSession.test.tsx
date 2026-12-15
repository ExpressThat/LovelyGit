// @vitest-environment jsdom
import { act, renderHook, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
	sendRequestWithResponse,
	subscribeToServerEvent,
} from "@/lib/commands";
import { toast } from "@/lib/toast";
import { deferred } from "@/test/remoteSync";
import {
	clearBisectStateCache,
	getCachedBisectState,
	setCachedBisectState,
} from "./bisectStateCache";
import {
	CACHED_BISECT_REFRESH_DELAY_MS,
	useBisectSession,
} from "./useBisectSession";

vi.mock("@/lib/commands", () => ({
	sendRequestWithResponse: vi.fn(),
	subscribeToServerEvent: vi.fn(() => vi.fn()),
}));
vi.mock("@/lib/toast", () => ({
	toast: {
		error: vi.fn(),
		loading: vi.fn(() => "toast"),
		dismiss: vi.fn(),
		success: vi.fn(),
	},
}));

const activeState = {
	badCommit: "b".repeat(40),
	currentCommit: "c".repeat(40),
	currentSubject: "Midpoint",
	firstBadCommit: null,
	isNoCheckout: false,
	revisionError: null,
	stateId: "candidate-a",
	goodCommits: ["a".repeat(40)],
	isActive: true,
	startingReference: "main",
};

describe("useBisectSession", () => {
	beforeEach(() => {
		clearBisectStateCache();
		vi.clearAllMocks();
	});

	afterEach(() => vi.useRealTimers());

	it("does not publish a delayed mutation into another repository", async () => {
		setCachedBisectState("one", activeState);
		const second = {
			...activeState,
			currentCommit: "d".repeat(40),
			stateId: "candidate-b",
		};
		setCachedBisectState("two", second);
		const request = deferred<typeof activeState>();
		vi.mocked(sendRequestWithResponse).mockReturnValueOnce(request.promise);
		const refresh = vi.fn();
		const { result, rerender } = renderHook(
			(id: string) => useBisectSession(id, refresh),
			{ initialProps: "one" },
		);
		act(() => {
			void result.current.run("MarkGood");
			void result.current.run("MarkBad");
		});
		expect(sendRequestWithResponse).toHaveBeenCalledOnce();
		rerender("two");
		await act(async () => {
			request.resolve({ ...activeState, isActive: false });
			await request.promise;
		});
		expect(result.current.busyAction).toBeNull();
		expect(result.current.state).toEqual(second);
		expect(getCachedBisectState("two")).toEqual(second);
		expect(toast.success).not.toHaveBeenCalled();
		expect(refresh).not.toHaveBeenCalled();
	});

	it("blocks stale actions when an active checkout goes offline until a successful reload", async () => {
		setCachedBisectState("one", activeState);
		vi.mocked(sendRequestWithResponse)
			.mockRejectedValueOnce(new Error("Checkout disappeared"))
			.mockResolvedValue(activeState);
		const { result } = renderHook(() => useBisectSession("one"));
		await act(() => result.current.load());
		expect(result.current.error).toBe("Checkout disappeared");
		await act(() => result.current.run("Reset"));
		expect(sendRequestWithResponse).toHaveBeenCalledOnce();
		await act(() => result.current.load());
		expect(result.current.error).toBeNull();
		await act(() => result.current.run("Reset"));
		expect(sendRequestWithResponse).toHaveBeenCalledTimes(3);
	});

	it("requires a reload after a timeout with an uncertain outcome", async () => {
		setCachedBisectState("one", activeState);
		vi.mocked(sendRequestWithResponse)
			.mockRejectedValueOnce(
				new Error("Timed out waiting for 'ManageBisect' response."),
			)
			.mockResolvedValueOnce(activeState);
		const { result } = renderHook(() => useBisectSession("one"));
		await act(() => result.current.run("Skip"));
		expect(result.current.error).toContain("Git may still be running");
		expect(result.current.state).toBeNull();
		await act(() => result.current.run("Skip"));
		expect(sendRequestWithResponse).toHaveBeenCalledOnce();
		await act(() => result.current.load());
		expect(result.current.state).toEqual(activeState);
	});
	it("uses cached state until an explicit invalidation", () => {
		vi.useFakeTimers();
		setCachedBisectState("repo", activeState);
		vi.mocked(sendRequestWithResponse).mockResolvedValue(activeState);
		const { result } = renderHook(() => useBisectSession("repo"));

		expect(result.current.state).toBe(activeState);
		expect(result.current.isLoading).toBe(false);
		expect(sendRequestWithResponse).not.toHaveBeenCalled();
		act(() => vi.advanceTimersByTime(CACHED_BISECT_REFRESH_DELAY_MS));
		expect(sendRequestWithResponse).not.toHaveBeenCalled();
	});

	it("does not reread cached state while switching tabs", () => {
		vi.useFakeTimers();
		setCachedBisectState("repo-a", activeState);
		setCachedBisectState("repo-b", activeState);
		vi.mocked(sendRequestWithResponse).mockResolvedValue(activeState);
		const { rerender } = renderHook(
			({ repositoryId }) => useBisectSession(repositoryId),
			{ initialProps: { repositoryId: "repo-a" } },
		);

		rerender({ repositoryId: "repo-b" });
		act(() => vi.advanceTimersByTime(CACHED_BISECT_REFRESH_DELAY_MS));

		expect(sendRequestWithResponse).not.toHaveBeenCalled();
	});

	it("delays an uncached discovery read", async () => {
		vi.useFakeTimers();
		vi.mocked(sendRequestWithResponse).mockResolvedValue(activeState);
		const { result } = renderHook(() => useBisectSession("repo"));

		expect(sendRequestWithResponse).not.toHaveBeenCalled();
		act(() => vi.advanceTimersByTime(CACHED_BISECT_REFRESH_DELAY_MS));
		await act(async () => Promise.resolve());

		expect(result.current.state).toEqual(activeState);
	});

	it("loads native state and marks the current revision good", async () => {
		const onRepositoryChanged = vi.fn();
		vi.mocked(sendRequestWithResponse).mockResolvedValue(activeState);
		const { result } = renderHook(() =>
			useBisectSession("repo", onRepositoryChanged),
		);
		await waitFor(() => expect(result.current.state).toEqual(activeState));

		await act(() => result.current.run("MarkGood"));

		expect(sendRequestWithResponse).toHaveBeenLastCalledWith(
			{
				arguments: {
					action: "MarkGood",
					goodCommit: null,
					expectedStateId: "candidate-a",
					repositoryId: "repo",
				},
				commandType: "ManageBisect",
			},
			{ timeoutMs: 30_000 },
		);
		expect(subscribeToServerEvent).toHaveBeenCalledWith(
			"CommitGraphChanged",
			expect.any(Function),
		);
		expect(getCachedBisectState("repo")).toEqual(activeState);
		expect(onRepositoryChanged).toHaveBeenCalledOnce();
	});

	it("refreshes immediately after a graph invalidation", () => {
		let graphChanged: (() => void) | undefined;
		vi.useFakeTimers();
		setCachedBisectState("repo", activeState);
		vi.mocked(subscribeToServerEvent).mockImplementation((_event, listener) => {
			graphChanged = () => listener({ repositoryId: "repo", generation: 1 });
			return vi.fn();
		});
		vi.mocked(sendRequestWithResponse).mockResolvedValue(activeState);
		renderHook(() => useBisectSession("repo"));

		act(() => graphChanged?.());

		expect(sendRequestWithResponse).toHaveBeenCalledOnce();
		act(() => vi.advanceTimersByTime(CACHED_BISECT_REFRESH_DELAY_MS));
		expect(sendRequestWithResponse).toHaveBeenCalledOnce();
	});

	it("surfaces delayed load failure and can load successfully on retry", async () => {
		vi.mocked(sendRequestWithResponse)
			.mockRejectedValueOnce(new Error("Repository disappeared"))
			.mockResolvedValueOnce(activeState);
		const { result } = renderHook(() => useBisectSession("repo"));

		await waitFor(() =>
			expect(toast.error).toHaveBeenCalledWith("Repository disappeared"),
		);
		expect(result.current.state).toBeNull();
		expect(toast.error).toHaveBeenCalledWith("Repository disappeared");

		await act(() => result.current.load());
		expect(result.current.state).toEqual(activeState);
	});

	it("failed progression preserves state, re-enables controls, and permits retry", async () => {
		const onRepositoryChanged = vi.fn();
		vi.mocked(sendRequestWithResponse)
			.mockResolvedValueOnce(activeState)
			.mockRejectedValueOnce(new Error("Git bisect failed"))
			.mockResolvedValueOnce(activeState);
		const { result } = renderHook(() =>
			useBisectSession("repo", onRepositoryChanged),
		);
		await waitFor(() => expect(result.current.state).toEqual(activeState));

		await act(() => result.current.run("MarkBad"));

		expect(result.current.state).toEqual(activeState);
		expect(result.current.busyAction).toBeNull();
		expect(toast.error).toHaveBeenCalledWith("Git bisect failed", {
			id: "toast",
		});
		expect(onRepositoryChanged).not.toHaveBeenCalled();

		await act(() => result.current.run("MarkBad"));
		expect(sendRequestWithResponse).toHaveBeenCalledTimes(3);
		expect(toast.success).toHaveBeenCalled();
		expect(onRepositoryChanged).toHaveBeenCalledOnce();
	});
});
