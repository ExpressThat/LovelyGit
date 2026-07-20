import { beforeEach, describe, expect, it, vi } from "vitest";
import { loadWorkingTreeChangesForDisplay } from "./loadWorkingTreeChangesForDisplay";
import { createEmptyWorkingTreeChanges } from "./OptimisticWorkingTreeChanges";
import {
	loadWorkingTreeChangeSummary,
	loadWorkingTreeChanges,
} from "./WorkingTreeChangesRequests";
import { clearWorkingTreeSummaryCache } from "./workingTreeSummaryCache";

vi.mock("./WorkingTreeChangesRequests", () => ({
	loadWorkingTreeChangeSummary: vi.fn(),
	loadWorkingTreeChanges: vi.fn(),
}));

const loadChanges = vi.mocked(loadWorkingTreeChanges);
const loadSummary = vi.mocked(loadWorkingTreeChangeSummary);

describe("loadWorkingTreeChangesForDisplay", () => {
	beforeEach(() => {
		clearWorkingTreeSummaryCache();
		vi.clearAllMocks();
	});

	it("uses bounded paging when the preliminary policy rejects eager hydration", async () => {
		loadSummary.mockResolvedValue({
			hasChanges: true,
			isComplete: true,
			shouldPreloadChanges: false,
			totalCount: 100_000,
		});
		const paged = { ...createEmptyWorkingTreeChanges(), isComplete: false };
		const loadPaged = vi.fn().mockResolvedValue(paged);

		const result = await loadWorkingTreeChangesForDisplay(
			"repo",
			loadPaged,
			vi.fn(),
		);

		expect(result).toEqual({ changes: paged, isPaged: true });
		expect(loadPaged).toHaveBeenCalledWith("repo");
		expect(loadChanges).not.toHaveBeenCalled();
	});

	it("retains eager hydration for bounded summaries", async () => {
		loadSummary.mockResolvedValue({
			hasChanges: true,
			isComplete: true,
			shouldPreloadChanges: true,
			totalCount: 2,
		});
		const changes = createEmptyWorkingTreeChanges();
		loadChanges.mockResolvedValue(changes);

		const result = await loadWorkingTreeChangesForDisplay(
			"repo",
			vi.fn(),
			vi.fn(),
		);

		expect(result).toEqual({ changes, isPaged: false });
		expect(loadChanges).toHaveBeenCalledOnce();
	});

	it("surfaces summary failures without starting either expensive path", async () => {
		loadSummary.mockRejectedValue(new Error("status failed"));
		const loadPaged = vi.fn();

		await expect(
			loadWorkingTreeChangesForDisplay("repo", loadPaged, vi.fn()),
		).rejects.toThrow("status failed");
		expect(loadPaged).not.toHaveBeenCalled();
		expect(loadChanges).not.toHaveBeenCalled();
	});
});
