// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
import { useState } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { sendRequestWithResponse } from "@/lib/commands";
import { clearCommitFileDiffCache } from "@/lib/commitFileDiffCache";
import { CommitFileDiffView } from "./CommitFileDiffView";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/settings/settingsStore", () => ({
	setSetting: vi.fn(),
	useSetting: (name: string) =>
		({
			CommitDiffContextLines: 3,
			CommitDiffIgnoreWhitespace: false,
			CommitDiffLineDisplayMode: "Changes",
			CommitDiffViewMode: "Combined",
			CommitDiffWrapLines: false,
		})[name],
}));

const file = {
	additions: 1,
	deletions: 1,
	isBinary: false,
	oldPath: null,
	path: "src/long-folder/important-file.ts",
	status: "Modified",
};

const loadedDiff = {
	commitHash: "commit",
	hasDifferences: false,
	isBinary: false,
	lines: [],
	path: file.path,
	status: "M",
	viewMode: "Combined",
};

function DiffView({ onClose }: { onClose: () => void }) {
	return (
		<CommitFileDiffView
			commitHash="commit"
			file={file}
			onClose={onClose}
			parentIndex={0}
			repositoryId="repo"
		/>
	);
}

describe("CommitFileDiffView accessibility", () => {
	beforeEach(() => {
		vi.clearAllMocks();
		clearCommitFileDiffCache();
		vi.mocked(sendRequestWithResponse).mockResolvedValue(loadedDiff);
	});

	it("names the diff region and exposes loading progress", () => {
		vi.mocked(sendRequestWithResponse).mockReturnValue(new Promise(() => {}));
		render(<DiffView onClose={vi.fn()} />);

		expect(screen.getByRole("region", { name: file.path })).toBeInTheDocument();
		expect(
			screen.getByRole("status", { name: "Loading file diff" }),
		).toBeVisible();
	});

	it("retries a failed request in place", async () => {
		vi.mocked(sendRequestWithResponse)
			.mockRejectedValueOnce(new Error("Diff unavailable"))
			.mockResolvedValueOnce(loadedDiff);
		render(<DiffView onClose={vi.fn()} />);

		expect(await screen.findByRole("alert")).toHaveTextContent(
			"Diff unavailable",
		);
		fireEvent.click(screen.getByRole("button", { name: "Retry" }));

		expect(await screen.findByText("No textual differences.")).toBeVisible();
		expect(sendRequestWithResponse).toHaveBeenCalledTimes(2);
	});

	it("focuses the diff close action and restores the file trigger on Escape", async () => {
		function Harness() {
			const [open, setOpen] = useState(false);
			return (
				<>
					<button onClick={() => setOpen(true)} type="button">
						Open file
					</button>
					{open ? <DiffView onClose={() => setOpen(false)} /> : null}
				</>
			);
		}

		render(<Harness />);
		const trigger = screen.getByRole("button", { name: "Open file" });
		trigger.focus();
		fireEvent.click(trigger);

		expect(screen.getByRole("button", { name: "Close diff" })).toHaveFocus();
		fireEvent.keyDown(window, { key: "Escape" });
		expect(screen.queryByRole("button", { name: "Close diff" })).toBeNull();
		expect(trigger).toHaveFocus();
	});
});
