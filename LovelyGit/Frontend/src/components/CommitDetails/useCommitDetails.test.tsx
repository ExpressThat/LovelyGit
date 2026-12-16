// @vitest-environment jsdom

import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { CommitDetailsResponse } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import {
	clearCommitDetailsCache,
	loadCommitDetails,
} from "@/lib/commitDetailsCache";
import { useCommitDetails } from "./useCommitDetails";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));

describe("useCommitDetails", () => {
	beforeEach(() => {
		clearCommitDetailsCache();
		vi.clearAllMocks();
	});

	it("loads details relative to the selected merge parent", async () => {
		vi.mocked(sendRequestWithResponse).mockResolvedValue(
			details("feature.txt"),
		);
		const { result } = renderHook(() =>
			useCommitDetails("repo", "merge", 1, 0),
		);

		await waitFor(() => expect(result.current.state.status).toBe("loaded"));
		if (result.current.state.status === "loaded") {
			expect(result.current.state.comparisonParentIndex).toBe(1);
		}
		expect(sendRequestWithResponse).toHaveBeenCalledWith({
			commandType: "GetCommitDetails",
			arguments: {
				commitHash: "merge",
				parentIndex: 1,
				repositoryId: "repo",
			},
		});
	});

	it("renders prefetched details in the initial state", async () => {
		vi.mocked(sendRequestWithResponse).mockResolvedValue(details("large.txt"));
		await loadCommitDetails("repo", "large", 0);
		const { result } = renderHook(() =>
			useCommitDetails("repo", "large", 0, 0),
		);

		expect(result.current.state.status).toBe("loaded");
		if (result.current.state.status === "loaded") {
			expect(result.current.state.details.changedFiles[0]?.path).toBe(
				"large.txt",
			);
			expect(result.current.state.comparisonParentIndex).toBe(0);
			expect(result.current.state.isRefreshing).toBe(false);
		}
		expect(sendRequestWithResponse).toHaveBeenCalledTimes(1);
	});

	it("keeps existing details visible while another parent loads", async () => {
		let resolveSecond: (value: CommitDetailsResponse) => void = () => undefined;
		vi.mocked(sendRequestWithResponse)
			.mockResolvedValueOnce(details("feature.txt"))
			.mockImplementationOnce(
				() =>
					new Promise((resolve) => {
						resolveSecond = resolve;
					}),
			);
		const { result, rerender } = renderHook(
			({ parent }) => useCommitDetails("repo", "merge", parent, 0),
			{ initialProps: { parent: 0 } },
		);
		await waitFor(() => expect(result.current.state.status).toBe("loaded"));

		rerender({ parent: 1 });
		await waitFor(() => {
			expect(result.current.state.status).toBe("loaded");
			if (result.current.state.status === "loaded") {
				expect(result.current.state.isRefreshing).toBe(true);
				expect(result.current.state.comparisonParentIndex).toBe(0);
				expect(result.current.state.details.changedFiles[0]?.path).toBe(
					"feature.txt",
				);
			}
		});
		await act(() => resolveSecond(details("main.txt")));
		await waitFor(() => {
			if (result.current.state.status === "loaded") {
				expect(result.current.state.isRefreshing).toBe(false);
				expect(result.current.state.comparisonParentIndex).toBe(1);
				expect(result.current.state.details.changedFiles[0]?.path).toBe(
					"main.txt",
				);
			}
		});
	});

	it("preserves details after failure and retries the same parent", async () => {
		vi.mocked(sendRequestWithResponse)
			.mockResolvedValueOnce(details("feature.txt"))
			.mockRejectedValueOnce(new Error("Parent object is unavailable"))
			.mockResolvedValueOnce(details("main.txt"));
		const { result, rerender } = renderHook(
			({ parent }) => useCommitDetails("repo", "merge", parent, 0),
			{ initialProps: { parent: 0 } },
		);
		await waitFor(() => expect(result.current.state.status).toBe("loaded"));
		rerender({ parent: 1 });
		await waitFor(() => {
			if (result.current.state.status === "loaded") {
				expect(result.current.state.refreshError).toBe(
					"Parent object is unavailable",
				);
				expect(result.current.state.comparisonParentIndex).toBe(0);
			}
		});

		act(() => result.current.retry());
		await waitFor(() => {
			if (result.current.state.status === "loaded") {
				expect(result.current.state.refreshError).toBeNull();
				expect(result.current.state.comparisonParentIndex).toBe(1);
				expect(result.current.state.details.changedFiles[0]?.path).toBe(
					"main.txt",
				);
			}
		});
		expect(sendRequestWithResponse).toHaveBeenCalledTimes(3);
	});

	it.each([
		{
			initial: { commit: "first", repository: "repo" },
			label: "commit",
			next: { commit: "second", repository: "repo" },
		},
		{
			initial: { commit: "same", repository: "repo-a" },
			label: "repository",
			next: { commit: "same", repository: "repo-b" },
		},
	])("does not retain another $label while the new request loads or fails", async ({
		initial,
		next,
	}) => {
		let rejectSecond: (reason: Error) => void = () => undefined;
		vi.mocked(sendRequestWithResponse)
			.mockResolvedValueOnce(details("old.txt"))
			.mockImplementationOnce(
				() =>
					new Promise((_, reject) => {
						rejectSecond = reject;
					}),
			);
		const { result, rerender } = renderHook(
			(props) => useCommitDetails(props.repository, props.commit, 0, 0),
			{ initialProps: initial },
		);
		await waitFor(() => expect(result.current.state.status).toBe("loaded"));

		rerender(next);
		await waitFor(() => expect(result.current.state.status).toBe("loading"));
		await act(() => rejectSecond(new Error("Selected commit is unavailable")));
		await waitFor(() => expect(result.current.state.status).toBe("error"));
		if (result.current.state.status === "error") {
			expect(result.current.state.message).toBe(
				"Selected commit is unavailable",
			);
		}
	});
});

function details(path: string): CommitDetailsResponse {
	return {
		author: "Ada",
		body: "",
		changedFiles: [
			{
				additions: 1,
				deletions: 0,
				isBinary: false,
				oldPath: null,
				path,
				status: "A",
			},
		],
		date: 1,
		email: "ada@example.test",
		hash: "a".repeat(40),
		hasLineStats: true,
		hasUnavailableObjects: false,
		message: "Merge",
		parents: ["b".repeat(40), "c".repeat(40)],
		signatureKind: "None",
		stats: { additions: 1, deletions: 0 },
		subject: "Merge",
	};
}
