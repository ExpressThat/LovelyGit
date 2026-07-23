// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import { beforeEach, expect, it, vi } from "vitest";
import { sendRequestWithResponse } from "@/lib/commands";
import { clearCommitFileDiffCache } from "@/lib/commitFileDiffCache";
import { CommitFileDiffView } from "./CommitFileDiffView";

vi.mock("@/lib/commands", () => ({ sendRequestWithResponse: vi.fn() }));
vi.mock("@/lib/settings/settingsStore", () => ({
	useSetting: (setting: string) =>
		({
			CommitDiffContextLines: 3,
			CommitDiffIgnoreWhitespace: false,
			CommitDiffLineDisplayMode: "Changes",
			CommitDiffViewMode: "Combined",
			CommitDiffWrapLines: false,
		})[setting],
}));
vi.mock("./CommitFileDiffHeader", () => ({
	CommitFileDiffHeader: () => <div>Rename header</div>,
}));
vi.mock("./DiffContent", () => ({
	DiffContent: () => <div>Rename loaded</div>,
	LoadingDiff: () => <div>Loading</div>,
}));

beforeEach(() => {
	vi.clearAllMocks();
	clearCommitFileDiffCache();
	vi.mocked(sendRequestWithResponse).mockResolvedValue({
		commitHash: "rename",
		hasDifferences: false,
		isBinary: false,
		lines: [],
		path: "src/main.txt",
		status: "Renamed",
		viewMode: "Combined",
	});
});

it("requests a rename with its original path and isolates the cache entry", async () => {
	const renamedFile = {
		additions: 0,
		deletions: 0,
		isBinary: false,
		oldPath: "legacy/main.txt",
		path: "src/main.txt",
		status: "Renamed",
	};
	const first = render(
		<CommitFileDiffView
			commitHash="rename"
			file={renamedFile}
			onClose={vi.fn()}
			parentIndex={0}
			repositoryId="repo"
		/>,
	);
	await screen.findByText("Rename loaded");
	expect(sendRequestWithResponse).toHaveBeenCalledWith({
		commandType: "GetCommitFileDiff",
		arguments: {
			commitHash: "rename",
			comparisonCommitHash: null,
			ignoreWhitespace: false,
			oldPath: "legacy/main.txt",
			parentIndex: 0,
			path: "src/main.txt",
			repositoryId: "repo",
			viewMode: "Combined",
		},
	});
	first.unmount();

	render(
		<CommitFileDiffView
			commitHash="rename"
			file={{ ...renamedFile, oldPath: "another/main.txt" }}
			onClose={vi.fn()}
			parentIndex={0}
			repositoryId="repo"
		/>,
	);
	await screen.findByText("Rename loaded");
	expect(sendRequestWithResponse).toHaveBeenCalledTimes(2);
});
