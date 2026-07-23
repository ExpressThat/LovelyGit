// @vitest-environment jsdom

import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, expect, it, vi } from "vitest";
import type {
	CommitFileDiffResponse,
	WorkingTreeChangedFile,
} from "@/generated/types";
import { sendRequestWithResponse } from "@/lib/commands";
import { WorkingTreeFileDiffView } from "./WorkingTreeFileDiffView";

vi.mock("@/lib/commands", () => ({
	sendRequestWithResponse: vi.fn(),
}));

vi.mock("@/lib/settings/settingsStore", () => ({
	useSetting: (name: string) =>
		({
			CommitDiffContextLines: 3,
			CommitDiffIgnoreWhitespace: false,
			CommitDiffLineDisplayMode: "Changes",
			CommitDiffViewMode: "SideBySide",
			CommitDiffWrapLines: false,
		})[name],
}));

vi.mock("../CommitFileDiff/DiffContent", () => ({
	DiffContent: () => <div>Rendered diff content</div>,
}));

vi.mock("./WorkingTreeDiffHeader", () => ({
	WorkingTreeDiffHeader: ({ isBinary }: { isBinary: boolean }) => (
		<div>Header binary: {String(isBinary)}</div>
	),
}));

const send = vi.mocked(sendRequestWithResponse);

beforeEach(() => {
	send.mockReset();
});

it("loads a rename using its original path and shows final-newline state", async () => {
	send.mockResolvedValueOnce(
		diff({
			newMissingFinalNewline: true,
			status: "Renamed",
		}),
	);
	const renamed = file({
		oldPath: "legacy/日本語.txt",
		path: "src/日本語.txt",
		status: "Renamed",
	});

	render(
		<WorkingTreeFileDiffView
			file={renamed}
			onClose={vi.fn()}
			repositoryId="repo-1"
		/>,
	);

	expect(await screen.findByText("Rendered diff content")).toBeVisible();
	expect(screen.getByText("After: no newline at end of file")).toBeVisible();
	expect(send).toHaveBeenCalledWith({
		commandType: "GetWorkingTreeFileDiff",
		arguments: {
			group: "Staged",
			ignoreWhitespace: false,
			oldPath: "legacy/日本語.txt",
			path: "src/日本語.txt",
			repositoryId: "repo-1",
			viewMode: "SideBySide",
		},
	});
});

it("recovers from a failed load without closing the diff", async () => {
	const user = userEvent.setup();
	send
		.mockRejectedValueOnce(new Error("Temporary diff failure"))
		.mockResolvedValueOnce(diff());

	render(
		<WorkingTreeFileDiffView
			file={file()}
			onClose={vi.fn()}
			repositoryId="repo-1"
		/>,
	);

	expect(await screen.findByText("Temporary diff failure")).toBeVisible();
	await user.click(screen.getByRole("button", { name: "Retry" }));

	expect(await screen.findByText("Rendered diff content")).toBeVisible();
	await waitFor(() => expect(send).toHaveBeenCalledTimes(2));
});

it("uses the loaded payload as the authoritative binary state", async () => {
	send.mockResolvedValueOnce(diff({ isBinary: true }));

	render(
		<WorkingTreeFileDiffView
			file={file({ isBinary: false })}
			onClose={vi.fn()}
			repositoryId="repo-1"
		/>,
	);

	expect(await screen.findByText("Header binary: true")).toBeVisible();
});

function file(
	overrides: Partial<WorkingTreeChangedFile> = {},
): WorkingTreeChangedFile {
	return {
		additions: 0,
		deletions: 0,
		group: "Staged",
		isBinary: false,
		oldPath: null,
		path: "src/file.txt",
		status: "Modified",
		...overrides,
	};
}

function diff(
	overrides: Partial<CommitFileDiffResponse> = {},
): CommitFileDiffResponse {
	return {
		commitHash: "WORKTREE",
		compactLineCount: 0,
		compactLineSchema: "",
		compactLinesGzipBase64: "",
		compactSourceBundleGzipBase64: "",
		compactSourceSchema: "",
		hasDifferences: true,
		isBinary: false,
		isTruncated: false,
		lines: [],
		newLineEnding: "\n",
		newLineEndingOverrides: [],
		newMissingFinalNewline: false,
		oldLineEnding: "\n",
		oldLineEndingOverrides: [],
		oldMissingFinalNewline: false,
		path: "src/file.txt",
		status: "Modified",
		truncationMessage: "",
		viewMode: "SideBySide",
		virtualChangeType: "",
		virtualLineCount: 0,
		virtualText: "",
		virtualTextEncoding: "",
		virtualTextGzipBase64: "",
		...overrides,
	};
}
