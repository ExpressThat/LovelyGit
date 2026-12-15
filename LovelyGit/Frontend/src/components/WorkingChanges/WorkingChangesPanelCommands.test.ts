import { beforeEach, describe, expect, it, vi } from "vitest";
import type { WorkingTreeChangesResponse } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import {
	commitStagedChanges,
	loadHeadCommitMessage,
} from "./WorkingChangesPanelCommands";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/toast", () => ({ toast: { success: vi.fn() } }));
vi.mock("./WorkingTreePaintBoundary", () => ({
	waitForWorkingTreePaint: vi.fn().mockResolvedValue(undefined),
}));

describe("working changes commit commands", () => {
	beforeEach(() => vi.clearAllMocks());

	it("does not create a normal commit without staged changes", async () => {
		const harness = createCommitHarness({ amend: false });

		await commitStagedChanges(harness);

		expect(sendRequestWithResponse).not.toHaveBeenCalled();
	});

	it("allows a message-only amend and clears the form after success", async () => {
		const harness = createCommitHarness({ amend: true });

		await commitStagedChanges(harness);

		expect(sendRequestWithResponse).toHaveBeenCalledWith(
			{
				arguments: {
					amend: true,
					expectedHeadHash: "a".repeat(40),
					expectedHeadReference: "refs/heads/main",
					body: "Updated body",
					repositoryId: "repo",
					sign: true,
					title: "Updated title",
				},
				commandType: "CommitStagedChanges",
			},
			{ timeoutMs: 120_000 },
		);
		expect(harness.onCommitted).toHaveBeenCalledOnce();
		expect(harness.onCommitSuccess).toHaveBeenCalledOnce();
	});

	it("keeps the amend form intact and shows native failures", async () => {
		vi.mocked(sendRequestWithResponse).mockRejectedValueOnce(
			new Error("signing failed"),
		);
		const harness = createCommitHarness({ amend: true });

		await commitStagedChanges(harness);

		expect(harness.setActionError).toHaveBeenLastCalledWith("signing failed");
		expect(harness.onCommitted).not.toHaveBeenCalled();
		expect(harness.setIsCommitting).toHaveBeenLastCalledWith(false);
	});

	it("requires a preview hash before submitting an amend", async () => {
		const harness = createCommitHarness({ amend: true });
		await commitStagedChanges({ ...harness, expectedHeadHash: null });
		expect(harness.setActionError).toHaveBeenCalledWith(
			"Load a valid commit preview before amending.",
		);
		expect(sendRequestWithResponse).not.toHaveBeenCalled();
		expect(harness.onCommitted).not.toHaveBeenCalled();
	});

	it("loads the HEAD message through the dedicated native read", async () => {
		vi.mocked(sendRequestWithResponse).mockResolvedValueOnce({
			body: "Body",
			hash: "a".repeat(40),
			title: "Title",
		});

		await expect(loadHeadCommitMessage("repo")).resolves.toMatchObject({
			title: "Title",
		});
		expect(sendRequestWithResponse).toHaveBeenCalledWith({
			arguments: { repositoryId: "repo" },
			commandType: "GetHeadCommitMessage",
		});
	});
});

function createCommitHarness({ amend }: { amend: boolean }) {
	return {
		amend,
		expectedHeadHash: amend ? "a".repeat(40) : null,
		expectedHeadReference: amend ? "refs/heads/main" : null,
		changes: emptyChanges(),
		commitBody: "Updated body",
		commitTitle: "Updated title",
		onCommitSuccess: vi.fn(),
		repositoryId: "repo",
		sign: true,
		setActionError: vi.fn(),
		onCommitted: vi.fn(),
		setIsCommitting: vi.fn(),
	};
}

function emptyChanges(): WorkingTreeChangesResponse {
	return {
		isComplete: true,
		staged: [],
		totalCount: 0,
		unmerged: [],
		unstaged: [],
		untracked: [],
	};
}
