// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import { expect, it } from "vitest";
import type { CommitFileDiffResponse } from "@/generated/types";
import { DiffContent } from "./DiffContent";

it("explains an exact rename without implying a content modification", () => {
	render(
		<DiffContent
			contextLines={3}
			diff={response()}
			lineDisplayMode="Changes"
			wrapLines={false}
		/>,
	);

	expect(
		screen.getByText("File contents are unchanged; only the path changed."),
	).toBeVisible();
	expect(
		screen.getByText("There are no text edits to review for this rename."),
	).toBeVisible();
});

it("distinguishes a binary change from a failed diff request", () => {
	renderDiff({
		hasDifferences: true,
		isBinary: true,
		status: "Modified",
	});

	expect(
		screen.getByRole("status", {
			name: "Binary file diff is not available.",
		}),
	).toHaveTextContent(
		"The file changed, but its binary contents cannot be rendered as text.",
	);
});

it("describes a submodule entry instead of calling it a binary file", () => {
	renderDiff({
		hasDifferences: true,
		isBinary: true,
		status: "SubmoduleChanged",
	});

	expect(
		screen.getByRole("status", { name: "Submodule entry changed." }),
	).toHaveTextContent("nested repository contents");
	expect(screen.queryByText("Binary file diff is not available.")).toBeNull();
});

it("explains a mode-only executable change", () => {
	renderDiff({
		hasDifferences: false,
		status: "ModeChanged",
	});

	expect(
		screen.getByRole("status", { name: "File mode changed." }),
	).toHaveTextContent("executable bit changed");
});

it("explains a symlink change without renderable text", () => {
	renderDiff({
		hasDifferences: false,
		status: "SymlinkChanged",
	});

	expect(
		screen.getByRole("status", { name: "Symbolic link changed." }),
	).toHaveTextContent("link type or target metadata changed");
});

it("explains why an oversized diff was intentionally skipped", () => {
	renderDiff({
		isTruncated: true,
		status: "Modified",
		truncationMessage: "This fixture exceeds the safe rendering limit.",
	});

	expect(
		screen.getByRole("status", { name: "Diff too large to display" }),
	).toHaveTextContent("This fixture exceeds the safe rendering limit.");
});

function renderDiff(overrides: Partial<CommitFileDiffResponse>) {
	render(
		<DiffContent
			contextLines={3}
			diff={{ ...response(), ...overrides }}
			lineDisplayMode="Changes"
			wrapLines={false}
		/>,
	);
}

function response(): CommitFileDiffResponse {
	return {
		commitHash: "commit",
		compactLineCount: 0,
		compactLineSchema: "",
		compactLinesGzipBase64: "",
		compactSourceBundleGzipBase64: "",
		compactSourceSchema: "",
		hasDifferences: false,
		isBinary: false,
		isTruncated: false,
		lines: [],
		newLineEnding: null,
		newLineEndingOverrides: [],
		newMissingFinalNewline: false,
		oldLineEnding: null,
		oldLineEndingOverrides: [],
		oldMissingFinalNewline: false,
		path: "new.txt",
		status: "Renamed",
		truncationMessage: "",
		virtualChangeType: "",
		virtualLineCount: 0,
		virtualText: "",
		virtualTextEncoding: "",
		virtualTextGzipBase64: "",
		viewMode: "Combined",
	};
}
