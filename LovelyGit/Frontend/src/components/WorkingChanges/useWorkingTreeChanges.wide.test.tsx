// @vitest-environment jsdom

import { act, renderHook, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { subscribeToServerEvent } from "@/lib/commands";
import { useWorkingTreeChanges } from "./useWorkingTreeChanges";
import { BACKGROUND_FULL_PRELOAD_DELAY_MS } from "./useWorkingTreePreload";
import {
	loadWorkingTreeChangeSummary,
	loadWorkingTreeChanges,
} from "./WorkingTreeChangesRequests";
import { clearWorkingTreeChangesCache } from "./workingTreeChangesCache";
import { clearWorkingTreeSummaryCache } from "./workingTreeSummaryCache";

vi.mock("@/lib/commands", () => ({
	subscribeToServerEvent: vi.fn(() => vi.fn()),
}));
vi.mock("./WorkingTreeChangesRequests", () => ({
	loadWorkingTreeChangeSummary: vi.fn(),
	loadWorkingTreeChanges: vi.fn(),
}));

const loadChanges = vi.mocked(loadWorkingTreeChanges);
const loadSummary = vi.mocked(loadWorkingTreeChangeSummary);

describe("useWorkingTreeChanges wide repository summary", () => {
	beforeEach(() => {
		clearWorkingTreeSummaryCache();
		clearWorkingTreeChangesCache();
		vi.clearAllMocks();
		vi.mocked(subscribeToServerEvent).mockReturnValue(vi.fn());
		loadSummary.mockResolvedValueOnce({
			hasChanges: false,
			isComplete: false,
			shouldPreloadChanges: false,
			totalCount: 0,
		});
	});

	afterEach(() => vi.useRealTimers());

	it("leaves retryable state when its count-only completion fails", async () => {
		loadSummary.mockRejectedValueOnce(new Error("status failed"));
		const { result } = renderHook(() =>
			useWorkingTreeChanges("wide-repo", false),
		);

		await waitFor(() => expect(loadSummary).toHaveBeenCalledOnce());
		await act(async () => {
			await new Promise((resolve) =>
				setTimeout(resolve, BACKGROUND_FULL_PRELOAD_DELAY_MS),
			);
		});
		await waitFor(() => expect(result.current.isDirty).toBe(true));

		expect(result.current.isSummaryLoaded).toBe(false);
		expect(result.current.changes).toBeNull();
		expect(loadChanges).not.toHaveBeenCalled();
	});

	it("discards a count-only result after switching repositories", async () => {
		let finishOldSummary!: (summary: {
			hasChanges: boolean;
			isComplete: boolean;
			shouldPreloadChanges: boolean;
			totalCount: number;
		}) => void;
		loadSummary
			.mockReturnValueOnce(
				new Promise((resolve) => {
					finishOldSummary = resolve;
				}),
			)
			.mockResolvedValueOnce({
				hasChanges: true,
				isComplete: true,
				shouldPreloadChanges: false,
				totalCount: 2,
			});
		const { result, rerender } = renderHook(
			({ repositoryId }) => useWorkingTreeChanges(repositoryId, false),
			{ initialProps: { repositoryId: "wide-repo" } },
		);

		await waitFor(() => expect(loadSummary).toHaveBeenCalledOnce());
		await act(async () => {
			await new Promise((resolve) =>
				setTimeout(resolve, BACKGROUND_FULL_PRELOAD_DELAY_MS),
			);
		});
		await waitFor(() => expect(loadSummary).toHaveBeenCalledTimes(2));

		rerender({ repositoryId: "next-repo" });
		await waitFor(() => expect(loadSummary).toHaveBeenCalledTimes(3));
		act(() =>
			finishOldSummary({
				hasChanges: true,
				isComplete: true,
				shouldPreloadChanges: false,
				totalCount: 999,
			}),
		);
		await waitFor(() => expect(result.current.totalCount).toBe(2));

		expect(loadSummary).toHaveBeenLastCalledWith("next-repo", true);
		expect(loadChanges).not.toHaveBeenCalled();
	});
});
