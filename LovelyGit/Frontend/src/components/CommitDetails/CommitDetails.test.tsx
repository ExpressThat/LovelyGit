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
});

function renderDetails() {
	return render(detailsElement());
}

function detailsElement() {
	return (
		<CommitDetails
			commitHash={"a".repeat(40)}
			onOpenFileBlame={vi.fn()}
			onOpenFileHistory={vi.fn()}
			onParentIndexChange={vi.fn()}
			onSelectFile={vi.fn()}
			parentIndex={0}
			repositoryId="repo"
		/>
	);
}

function details(): CommitDetailsResponse {
	return {
		author: "Ada",
		body: "",
		changedFiles: [],
		date: 1,
		email: "ada@example.test",
		hash: "a".repeat(40),
		hasLineStats: true,
		message: "Recovered commit",
		parents: [],
		signatureKind: "None",
		stats: { additions: 0, deletions: 0 },
		subject: "Recovered commit",
	};
}
