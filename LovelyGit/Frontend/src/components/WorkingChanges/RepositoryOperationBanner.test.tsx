// @vitest-environment jsdom

import { render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { WorkingTreeChangesResponse } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { RepositoryOperationBanner } from "./RepositoryOperationBanner";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/toast", () => ({
	toast: {
		error: vi.fn(),
		loading: vi.fn(() => "toast"),
		success: vi.fn(),
		warning: vi.fn(),
	},
}));

const send = vi.mocked(sendRequestWithResponse);

describe("RepositoryOperationBanner", () => {
	beforeEach(() => vi.clearAllMocks());

	it("rechecks operation state when an equal-count status refresh arrives", async () => {
		send
			.mockResolvedValueOnce({ operation: "Merge", operationId: "first" })
			.mockResolvedValueOnce({ operation: "CherryPick", operationId: "next" });
		const props = {
			conflictCount: 1,
			onRefresh: vi.fn(),
			onRepositoryChanged: vi.fn(),
			repositoryId: "repo",
			workingTreeCount: 1,
		};
		const view = render(
			<RepositoryOperationBanner {...props} workingTreeRevision={changes()} />,
		);

		expect(
			await screen.findByRole("status", { name: "Merge in progress" }),
		).toBeVisible();
		view.rerender(
			<RepositoryOperationBanner {...props} workingTreeRevision={changes()} />,
		);

		expect(
			await screen.findByRole("status", { name: "Cherry-pick in progress" }),
		).toBeVisible();
		expect(send).toHaveBeenCalledTimes(2);
	});

	it("clears a failed check after the folder comes back on a later revision", async () => {
		send
			.mockRejectedValueOnce(new Error("Offline"))
			.mockResolvedValueOnce({ operation: null, operationId: null });
		const props = {
			conflictCount: 0,
			onRefresh: vi.fn(),
			onRepositoryChanged: vi.fn(),
			repositoryId: "repo",
			workingTreeCount: 0,
		};
		const view = render(
			<RepositoryOperationBanner {...props} workingTreeRevision={changes()} />,
		);
		expect(await screen.findByRole("alert")).toHaveTextContent("Offline");
		view.rerender(
			<RepositoryOperationBanner {...props} workingTreeRevision={changes()} />,
		);
		await waitFor(() => expect(screen.queryByRole("alert")).toBeNull());
		expect(screen.queryByRole("button")).toBeNull();
	});

	it("surfaces a refresh failure as an alert", async () => {
		send.mockRejectedValueOnce(new Error("Operation state unavailable"));
		render(
			<RepositoryOperationBanner
				conflictCount={0}
				onRefresh={vi.fn()}
				onRepositoryChanged={vi.fn()}
				repositoryId="repo"
				workingTreeCount={0}
				workingTreeRevision={changes()}
			/>,
		);

		await waitFor(() =>
			expect(screen.getByRole("alert")).toHaveTextContent(
				"Operation state unavailable",
			),
		);
	});
});

function changes(): WorkingTreeChangesResponse {
	return {
		isComplete: true,
		staged: [],
		totalCount: 1,
		unmerged: [],
		unstaged: [],
		untracked: [],
	};
}
