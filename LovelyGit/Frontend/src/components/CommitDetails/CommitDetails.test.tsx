// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import type { CommitDetailsResponse } from "@/generated/types";
import { CommitDetails } from "./CommitDetails";

const useCommitDetails = vi.hoisted(() => vi.fn());

vi.mock("./useCommitDetails", () => ({ useCommitDetails }));
vi.mock("./useCommitDetailsRefs", () => ({
	useCommitDetailsRefs: () => [],
}));

describe("CommitDetails", () => {
	it("retains file access while line totals are unavailable and lets the user retry", async () => {
		const user = userEvent.setup();
		const retry = vi.fn();
		const partial = {
			...details(),
			hasLineStats: false,
			hasUnavailableObjects: true,
			changedFiles: [
				{
					path: "chart.txt",
					status: "Modified",
					oldPath: null,
					isBinary: false,
					additions: 0,
					deletions: 0,
				},
			],
		};
		const state = {
			details: partial,
			status: "loaded",
			comparisonParentIndex: 0,
			isRefreshing: false,
			refreshError: null,
		};
		useCommitDetails.mockReturnValue({ retry, state });
		const select = vi.fn();
		const view = render(detailsElement(0, select));
		expect(screen.getByRole("alert")).toHaveTextContent(/Git objects/);
		expect(screen.getByRole("button", { name: /chart.txt/ })).toBeEnabled();
		expect(screen.queryByText("Deferred")).toBeNull();
		expect(screen.queryByText("+0")).toBeNull();
		await user.click(screen.getByRole("button", { name: /chart.txt/ }));
		const file = partial.changedFiles[0];
		expect(select).toHaveBeenCalledWith({ ...file, hasLineStats: false });
		expect(file).not.toHaveProperty("hasLineStats");
		await user.click(screen.getByRole("button", { name: "Retry" }));
		expect(retry).toHaveBeenCalledOnce();
		useCommitDetails.mockReturnValue({
			retry,
			state: { ...state, isRefreshing: true },
		});
		view.rerender(detailsElement());
		expect(screen.queryByRole("button", { name: "Retry" })).toBeNull();
		expect(screen.getByRole("status")).toHaveTextContent(
			"Checking file contents",
		);
		useCommitDetails.mockReturnValue({ retry, state: { ...state } });
		view.rerender(detailsElement());
		expect(screen.getByRole("button", { name: "Retry" })).toHaveFocus();
	});

	it("announces the initial loading state without exposing skeletons", () => {
		useCommitDetails.mockReturnValue({
			retry: vi.fn(),
			state: { status: "loading" },
		});

		const { container } = renderDetails();

		expect(
			screen.getByRole("status", { name: "Loading commit details" }),
		).toHaveAttribute("aria-live", "polite");
		expect(container.querySelectorAll(".animate-pulse")).toHaveLength(3);
		for (const skeleton of container.querySelectorAll(".animate-pulse")) {
			expect(skeleton).toHaveClass("commit-details-loading-skeleton");
		}
	});

	it("announces an initial failure and lets the user retry", async () => {
		const retry = vi.fn();
		const user = userEvent.setup();
		useCommitDetails.mockReturnValue({
			retry,
			state: { message: "Commit object is unavailable", status: "error" },
		});

		renderDetails();

		expect(screen.getByRole("alert")).toHaveTextContent(
			"Commit object is unavailable",
		);
		expect(screen.getByText("Couldn’t load commit details")).toBeVisible();
		await user.click(screen.getByRole("button", { name: "Retry" }));
		expect(retry).toHaveBeenCalledOnce();
	});

	it("moves focus to the loaded title after a successful retry", async () => {
		const user = userEvent.setup();
		useCommitDetails.mockReturnValue({
			retry: vi.fn(),
			state: { message: "Commit object is unavailable", status: "error" },
		});
		const view = renderDetails();

		await user.click(screen.getByRole("button", { name: "Retry" }));
		useCommitDetails.mockReturnValue({
			retry: vi.fn(),
			state: {
				details: details(),
				comparisonParentIndex: 0,
				isRefreshing: false,
				refreshError: null,
				status: "loaded",
			},
		});
		view.rerender(detailsElement());

		expect(
			screen.getByRole("heading", { name: "Recovered commit" }),
		).toHaveFocus();
	});

	it("returns focus to Retry when a retry fails again", async () => {
		const user = userEvent.setup();
		useCommitDetails.mockReturnValue({
			retry: vi.fn(),
			state: { message: "First failure", status: "error" },
		});
		const view = renderDetails();

		await user.click(screen.getByRole("button", { name: "Retry" }));
		useCommitDetails.mockReturnValue({
			retry: vi.fn(),
			state: { message: "Still unavailable", status: "error" },
		});
		view.rerender(detailsElement());

		expect(screen.getByRole("button", { name: "Retry" })).toHaveFocus();
	});

	it("labels refresh failures and restores focus after retry", async () => {
		const retry = vi.fn();
		const user = userEvent.setup();
		useCommitDetails.mockReturnValue({
			retry,
			state: {
				details: details(),
				comparisonParentIndex: 0,
				isRefreshing: false,
				refreshError: "Parent data became unavailable",
				status: "loaded",
			},
		});
		const view = renderDetails();

		expect(screen.getByText("Couldn’t refresh commit details")).toBeVisible();
		await user.click(screen.getByRole("button", { name: "Retry" }));
		useCommitDetails.mockReturnValue({
			retry,
			state: {
				details: details(),
				comparisonParentIndex: 0,
				isRefreshing: false,
				refreshError: null,
				status: "loaded",
			},
		});
		view.rerender(detailsElement());

		expect(
			screen.getByRole("heading", { name: "Recovered commit" }),
		).toHaveFocus();
	});

	it("keeps the loaded parent selected after another parent fails", () => {
		useCommitDetails.mockReturnValue({
			retry: vi.fn(),
			state: {
				details: details(["b".repeat(40), "c".repeat(40)]),
				comparisonParentIndex: 0,
				isRefreshing: false,
				refreshError: "Parent data became unavailable",
				status: "loaded",
			},
		});

		renderDetails(1);

		expect(screen.getByRole("button", { name: /parent 1/i })).toHaveAttribute(
			"aria-pressed",
			"true",
		);
		expect(screen.getByRole("button", { name: /parent 2/i })).toHaveAttribute(
			"aria-pressed",
			"false",
		);
	});
});

function renderDetails(parentIndex = 0) {
	return render(detailsElement(parentIndex));
}

function detailsElement(parentIndex = 0, onSelectFile = vi.fn()) {
	return (
		<CommitDetails
			commitHash={"a".repeat(40)}
			onOpenFileBlame={vi.fn()}
			onOpenFileHistory={vi.fn()}
			onParentIndexChange={vi.fn()}
			onSelectFile={onSelectFile}
			parentIndex={parentIndex}
			repositoryId="repo"
		/>
	);
}

function details(parents: string[] = []): CommitDetailsResponse {
	return {
		author: "Ada",
		body: "",
		changedFiles: [],
		date: 1,
		email: "ada@example.test",
		hash: "a".repeat(40),
		hasLineStats: true,
		hasUnavailableObjects: false,
		message: "Recovered commit",
		parents,
		signatureKind: "None",
		stats: { additions: 0, deletions: 0 },
		subject: "Recovered commit",
	};
}
