// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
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

		renderDetails();

		expect(
			screen.getByRole("status", { name: "Loading commit details" }),
		).toHaveAttribute("aria-live", "polite");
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
		await user.click(screen.getByRole("button", { name: "Retry" }));
		expect(retry).toHaveBeenCalledOnce();
	});
});

function renderDetails() {
	return render(
		<CommitDetails
			commitHash={"a".repeat(40)}
			onOpenFileBlame={vi.fn()}
			onOpenFileHistory={vi.fn()}
			onParentIndexChange={vi.fn()}
			onSelectFile={vi.fn()}
			parentIndex={0}
			repositoryId="repo"
		/>,
	);
}
