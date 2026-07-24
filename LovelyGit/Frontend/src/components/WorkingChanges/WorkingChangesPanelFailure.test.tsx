// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import type { WorkingTreeChangesResponse } from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { WorkingChangesPanel } from "./WorkingChangesPanel";

vi.mock("@/lib/commands", async (importOriginal) => ({
	...(await importOriginal<typeof import("@/lib/commands")>()),
	sendRequestWithResponse: vi.fn(),
}));

beforeEach(() => {
	vi.clearAllMocks();
	vi.stubGlobal(
		"requestAnimationFrame",
		vi.fn((callback: FrameRequestCallback) => {
			callback(0);
			return 1;
		}),
	);
});
afterEach(() => vi.unstubAllGlobals());

it("announces index failures without hiding the retryable file", async () => {
	vi.mocked(sendRequestWithResponse).mockRejectedValueOnce(
		new Error("index is locked"),
	);
	render(
		<WorkingChangesPanel
			changes={response()}
			error={null}
			isLoading={false}
			onCommitSuccess={vi.fn()}
			onOpenFileBlame={vi.fn()}
			onOpenFileHistory={vi.fn()}
			onRefresh={vi.fn()}
			onSelectFile={vi.fn()}
			repositoryId="repo"
			totalCount={1}
		/>,
	);

	fireEvent.click(screen.getByRole("button", { name: "Stage all changes" }));

	expect(await screen.findByRole("alert")).toHaveTextContent("index is locked");
	expect(
		screen.getByRole("button", { name: "Stage all changes" }),
	).toBeEnabled();
});

function response(): WorkingTreeChangesResponse {
	return {
		isComplete: true,
		staged: [],
		totalCount: 1,
		unmerged: [],
		unstaged: [
			{
				additions: 1,
				deletions: 0,
				group: "Unstaged",
				isBinary: false,
				oldPath: null,
				path: "file.ts",
				status: "Modified",
			},
		],
		untracked: [],
	};
}
