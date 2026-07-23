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
});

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
