// @vitest-environment jsdom

import { act, renderHook } from "@testing-library/react";
import { useState } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import type { WorkingTreeChangesPageResponse as Page } from "@/generated/types";
import { deferred } from "@/test/remoteSync";
import { useWorkingTreePaging } from "./useWorkingTreePaging";
import { loadWorkingTreeChangesPage } from "./WorkingTreeChangesRequests";
import type { WorkingTreeChangesState } from "./WorkingTreeChangesState";

vi.mock("./WorkingTreeChangesRequests", () => ({
	loadWorkingTreeChangesPage: vi.fn(),
}));
const load = vi.mocked(loadWorkingTreeChangesPage);
beforeEach(() => load.mockReset());

function page(snapshotId: string, offset = 0, group = "Working"): Page {
	return {
		snapshotId,
		offset,
		group,
		stagedCount: 300,
		workingCount: 600,
		unmergedCount: 0,
		files: [
			{
				path: `${snapshotId}-${offset}.txt`,
				group: group === "Working" ? "Unstaged" : "Staged",
				oldPath: null,
				status: "Modified",
				isBinary: false,
				additions: 0,
				deletions: 0,
			},
		],
	};
}

function setup() {
	const view = renderHook(
		(id: string) => {
			const [state, setState] = useState<WorkingTreeChangesState>({
				status: "idle",
				changes: null,
			});
			return { ...useWorkingTreePaging(id, setState), state, setState };
		},
		{ initialProps: "repo" },
	);

	const open = async (snapshot: string, repo = "repo") => {
		load
			.mockResolvedValueOnce(page(snapshot))
			.mockResolvedValueOnce(page(snapshot, 0, "Staged"));
		await act(async () => {
			const changes = await view.result.current.loadInitial(repo);
			view.result.current.setState({ status: "loaded", changes });
		});
	};
	const next = (offset = 250, group: "Working" | "Staged" = "Working") => {
		let promise!: Promise<void>;
		act(() => {
			const paging = view.result.current.paging;
			if (!paging) throw new Error("Expected a page");
			promise = paging.loadPage(group, offset);
		});
		return promise;
	};
	return { ...view, open, next };
}

it.each([
	"resolve",
	"reject",
])("drops a stale page %s after refreshing the same tab", async (outcome) => {
	const { open, next, result } = setup();
	await open("first");
	const slow = deferred<Page>();
	load.mockReturnValueOnce(slow.promise);
	const pending = next();
	await open("fresh");
	const newer = deferred<Page>();
	load.mockReturnValueOnce(newer.promise);
	const current = next();
	await act(async () => {
		if (outcome === "resolve") slow.resolve(page("first", 250));
		else slow.reject(new Error("Old snapshot expired"));
		await pending;
	});
	expect(result.current.state.status).toBe("loaded");
	expect(result.current.state.changes?.unstaged[0].path).toBe("fresh-0.txt");
	expect(result.current.paging?.workingOffset).toBe(0);
	expect(result.current.paging?.isLoading).toBe(true);
	await act(async () => {
		newer.resolve(page("fresh", 250));
		await current;
	});
	expect(result.current.state.changes?.unstaged[0].path).toBe("fresh-250.txt");
	expect(result.current.paging?.isLoading).toBe(false);
});

it("keeps the newest request in each group and stays busy while either is loading", async () => {
	const { open, next, result } = setup();
	await open("repo");
	const first = deferred<Page>();
	const staged = deferred<Page>();
	load
		.mockReturnValueOnce(first.promise)
		.mockReturnValueOnce(staged.promise)
		.mockResolvedValueOnce(page("repo", 500));
	const earlier = next();
	const other = next(250, "Staged");
	await act(async () => {
		await result.current.paging?.loadPage("Working", 500);
	});
	expect(result.current.paging?.isLoading).toBe(true);
	await act(async () => {
		first.resolve(page("repo", 250));
		await earlier;
	});
	await act(async () => {
		staged.resolve(page("repo", 250, "Staged"));
		await other;
	});
	expect(result.current.state.changes?.unstaged[0].path).toBe("repo-500.txt");
	expect(result.current.state.changes?.staged[0].path).toBe("repo-250.txt");
	expect(result.current.paging).toMatchObject({
		workingOffset: 500,
		stagedOffset: 250,
		isLoading: false,
	});
});

it("does not request staged files after leaving and returning to the original tab", async () => {
	const { result, open, rerender } = setup();
	const slow = deferred<Page>();
	load.mockReturnValueOnce(slow.promise);
	const pending = result.current.loadInitial("repo");
	rerender("next");
	rerender("repo");
	await open("fresh");
	await act(async () => {
		slow.resolve(page("obsolete"));
		await expect(pending).rejects.toThrow(/changed|superseded/i);
	});
	expect(load).toHaveBeenCalledTimes(3);
	expect(result.current.paging?.snapshotId).toBe("fresh");
});

it("drops errors and stale callbacks belonging to a different checkout", async () => {
	const { result, open, next, rerender } = setup();
	await open("original");
	const oldPage = result.current.paging;
	if (!oldPage) throw new Error("Expected a page");
	const slow = deferred<Page>();
	load.mockReturnValueOnce(slow.promise);
	const pending = next();
	rerender("other");
	await open("current", "other");
	await act(async () => {
		slow.reject(new Error("Detached drive"));
		await pending;
		await oldPage.loadPage("Working", 250);
	});
	expect(result.current.state.status).toBe("loaded");
	expect(result.current.state.changes?.unstaged[0].path).toBe("current-0.txt");
	expect(load).toHaveBeenCalledTimes(5);
});

it.each([
	{ snapshotId: "other" },
	{ group: "Staged" },
	{ offset: 0 },
	{ workingCount: 1 },
])("rejects inconsistent pages and allows a clean retry %o", async (invalid) => {
	const { open, result } = setup();
	await open("repo");
	load
		.mockResolvedValueOnce({ ...page("repo", 250), ...invalid })
		.mockResolvedValueOnce(page("repo", 250));
	await act(async () => {
		await result.current.paging?.loadPage("Working", 250);
	});
	expect(result.current.state).toMatchObject({
		status: "error",
		message: expect.stringMatching(/page/i),
	});
	expect(result.current.state.changes?.unstaged[0].path).toBe("repo-0.txt");
	expect(result.current.paging).toMatchObject({
		workingOffset: 0,
		isLoading: false,
	});
	await act(async () => {
		await result.current.paging?.loadPage("Working", 250);
	});
	expect(result.current.state.status).toBe("loaded");
	expect(result.current.state.changes?.unstaged[0].path).toBe("repo-250.txt");
});

it("avoids a second native request when the snapshot has no staged files", async () => {
	const { result } = setup();
	load.mockResolvedValueOnce({ ...page("repo"), stagedCount: 0 });
	await act(async () => {
		const changes = await result.current.loadInitial("repo");
		expect(changes.staged).toEqual([]);
		expect(changes.totalCount).toBe(600);
	});
	expect(load).toHaveBeenCalledOnce();
	expect(result.current.paging?.stagedCount).toBe(0);
});

it.each([
	"missing",
	"mismatch",
])("retains the last good snapshot after a %s first page", async (problem) => {
	const { result, open } = setup();
	await open("previous");
	if (problem === "missing") load.mockResolvedValueOnce(page(""));
	else
		load
			.mockResolvedValueOnce(page("new"))
			.mockResolvedValueOnce(page("wrong", 0, "Staged"));
	await act(async () => {
		await expect(result.current.loadInitial("repo")).rejects.toThrow(
			/page was unavailable/,
		);
	});
	expect(result.current.paging?.snapshotId).toBe("previous");
	expect(result.current.state.changes?.staged[0].path).toBe("previous-0.txt");
	await open("recovered");
	expect(result.current.paging?.snapshotId).toBe("recovered");
});
