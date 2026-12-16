// @vitest-environment jsdom

import { act, renderHook } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { sendRequestWithResponse } from "@/lib/commands";
import { toast } from "@/lib/toast";
import { useSubmoduleManager } from "./useSubmoduleManager";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/toast", () => ({ toast: { error: vi.fn(), success: vi.fn() } }));

describe("useSubmoduleManager", () => {
	beforeEach(() => vi.clearAllMocks());

	it("loads submodules through the native reader", async () => {
		vi.mocked(sendRequestWithResponse).mockResolvedValue([submodule]);
		const { result } = renderHook(() => useSubmoduleManager("repository-id"));

		await act(() => result.current.load());

		expect(sendRequestWithResponse).toHaveBeenCalledWith({
			arguments: { repositoryId: "repository-id" },
			commandType: "GetSubmodules",
		});
		expect(result.current.submodules).toEqual([submodule]);
	});

	it("runs a mutation and refreshes native state", async () => {
		vi.mocked(sendRequestWithResponse)
			.mockResolvedValueOnce([submodule])
			.mockResolvedValueOnce(undefined)
			.mockResolvedValueOnce([{ ...submodule, state: "Current" }]);
		const { result } = renderHook(() => useSubmoduleManager("repository-id"));

		await act(() => result.current.load());
		await act(() => result.current.run("deps/library", "Initialize"));

		expect(sendRequestWithResponse).toHaveBeenNthCalledWith(
			2,
			{
				arguments: {
					action: "Initialize",
					expectedReviewId: null,
					path: "deps/library",
					repositoryId: "repository-id",
				},
				commandType: "ManageSubmodule",
			},
			{ timeoutMs: 120_000 },
		);
		expect(result.current.submodules[0]?.state).toBe("Current");
	});

	it("surfaces load failure, re-enables loading, and permits retry", async () => {
		vi.mocked(sendRequestWithResponse)
			.mockRejectedValueOnce(new Error("Malformed .gitmodules"))
			.mockResolvedValueOnce([submodule]);
		const { result } = renderHook(() => useSubmoduleManager("repository-id"));

		await act(() => result.current.load());

		expect(result.current.error).toBe("Malformed .gitmodules");
		expect(result.current.isLoading).toBe(false);
		expect(result.current.submodules).toEqual([]);

		await act(() => result.current.load());
		expect(result.current.error).toBeNull();
		expect(result.current.submodules).toEqual([submodule]);
	});

	it("failed mutation preserves state, clears busy path, and permits retry", async () => {
		vi.mocked(sendRequestWithResponse)
			.mockResolvedValueOnce([submodule])
			.mockRejectedValueOnce(new Error("Submodule checkout failed"))
			.mockResolvedValueOnce(undefined)
			.mockResolvedValueOnce([{ ...submodule, state: "Current" }]);
		const { result } = renderHook(() => useSubmoduleManager("repository-id"));
		await act(() => result.current.load());

		await act(() => result.current.run("deps/library", "Initialize"));
		expect(result.current.submodules).toEqual([submodule]);
		expect(result.current.busyPath).toBeNull();
		expect(toast.error).toHaveBeenCalledWith("Submodule checkout failed", {
			duration: 8_000,
		});

		await act(() => result.current.run("deps/library", "Initialize"));
		expect(result.current.submodules[0]?.state).toBe("Current");
		expect(toast.success).toHaveBeenCalledWith("Submodule initialized");
	});
});

const submodule = {
	reviewId: null,
	branch: null,
	currentCommit: null,
	expectedCommit: "1".repeat(40),
	name: "library",
	path: "deps/library",
	state: "Uninitialized" as const,
	url: "../library.git",
};

it("does not submit an old review after the selected path changes identity", async () => {
	const row = { ...submodule, state: "Current" as const, reviewId: "new" };
	vi.mocked(sendRequestWithResponse).mockReset().mockResolvedValueOnce([row]);
	const { result } = renderHook(() => useSubmoduleManager("repo"));
	await act(async () => {
		await result.current.run("deps/library", "Update");
	});
	expect(sendRequestWithResponse).not.toHaveBeenCalled();
	await act(() => result.current.load());
	await act(async () => {
		await result.current.run(row.path, "Deinitialize", "old");
	});
	expect(sendRequestWithResponse).toHaveBeenCalledOnce();
	expect(result.current.failure).toMatch(/review/i);
	expect(result.current.submodules).toEqual([row]);
	expect(result.current.busyPath).toBeNull();
});
