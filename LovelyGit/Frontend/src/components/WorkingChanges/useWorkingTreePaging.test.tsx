// @vitest-environment jsdom

import { act, renderHook, waitFor } from "@testing-library/react";
import { useState } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type {
	WorkingTreeChangedFile,
	WorkingTreeChangesPageResponse,
} from "@/generated/types";
import { useWorkingTreePaging } from "./useWorkingTreePaging";
import { loadWorkingTreeChangesPage } from "./WorkingTreeChangesRequests";
import type { WorkingTreeChangesState } from "./WorkingTreeChangesState";

vi.mock("./WorkingTreeChangesRequests", () => ({
	loadWorkingTreeChangesPage: vi.fn(),
}));

const loadPage = vi.mocked(loadWorkingTreeChangesPage);

describe("useWorkingTreePaging", () => {
	beforeEach(() => vi.clearAllMocks());

	it("loads initial groups and replaces one page without losing the other", async () => {
		loadPage
			.mockResolvedValueOnce(page("Working", 0, [file("Unstaged", "one.txt")]))
			.mockResolvedValueOnce(page("Staged", 0, [file("Staged", "ready.txt")]))
			.mockResolvedValueOnce(
				page("Working", 250, [file("Untracked", "later.txt")]),
			);
		const { result } = renderPagingHook();

		await act(async () => {
			const changes = await result.current.loadInitial("repo");
			result.current.setState({ status: "loaded", changes });
		});
		await act(() => result.current.paging?.loadPage("Working", 250));

		expect(result.current.paging?.workingOffset).toBe(250);
		expect(result.current.state.changes?.untracked[0]?.path).toBe("later.txt");
		expect(result.current.state.changes?.staged[0]?.path).toBe("ready.txt");
		expect(result.current.paging?.isLoading).toBe(false);
	});

	it("keeps the current page retryable when a later page fails", async () => {
		loadPage
			.mockResolvedValueOnce(page("Working", 0, [file("Unstaged", "one.txt")]))
			.mockResolvedValueOnce(page("Staged", 0, []))
			.mockRejectedValueOnce(new Error("snapshot stale"));
		const { result } = renderPagingHook();
		await act(async () => {
			const changes = await result.current.loadInitial("repo");
			result.current.setState({ status: "loaded", changes });
		});

		await act(() => result.current.paging?.loadPage("Working", 250));

		expect(result.current.state.status).toBe("error");
		expect(result.current.state.changes?.unstaged[0]?.path).toBe("one.txt");
		expect(result.current.paging?.workingOffset).toBe(0);
		expect(result.current.paging?.isLoading).toBe(false);
	});

	it("drops paging state after switching repositories", async () => {
		loadPage
			.mockResolvedValueOnce(page("Working", 0, []))
			.mockResolvedValueOnce(page("Staged", 0, []));
		const { result, rerender } = renderPagingHook();
		await act(async () => void (await result.current.loadInitial("repo")));

		rerender({ repositoryId: "next" });
		await waitFor(() => expect(result.current.paging).toBeNull());
	});
});

function renderPagingHook() {
	return renderHook(
		({ repositoryId }) => {
			const [state, setState] = useState<WorkingTreeChangesState>({
				status: "idle",
				changes: null,
			});
			return {
				...useWorkingTreePaging(repositoryId, setState),
				setState,
				state,
			};
		},
		{ initialProps: { repositoryId: "repo" } },
	);
}

function page(
	group: "Working" | "Staged",
	offset: number,
	files: WorkingTreeChangedFile[],
): WorkingTreeChangesPageResponse {
	return {
		files,
		group,
		offset,
		snapshotId: "snapshot",
		stagedCount: 1,
		unmergedCount: 0,
		workingCount: 500,
	};
}

function file(
	group: WorkingTreeChangedFile["group"],
	path: string,
): WorkingTreeChangedFile {
	return {
		additions: 0,
		deletions: 0,
		group,
		isBinary: false,
		oldPath: null,
		path,
		status: "Modified",
	};
}
