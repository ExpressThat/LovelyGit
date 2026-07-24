// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
import { expect, it } from "vitest";
import type { CommitFileDiffResponse } from "@/generated/types";
import { VirtualTextDiff } from "./VirtualTextDiff";

it("makes every virtual text line keyboard-scrollable without mounting them all", () => {
	render(<VirtualTextDiff diff={response()} wrapLines />);

	const navigation = screen.getByRole("region", {
		name: "Large text diff keyboard navigation",
	});
	expect(navigation).toHaveAttribute("tabindex", "0");
	expect(navigation).toHaveAttribute(
		"aria-keyshortcuts",
		"ArrowDown ArrowUp PageDown PageUp Home End",
	);
	expect(navigation.firstElementChild).toHaveStyle({ height: "1800px" });
	Object.defineProperties(navigation, {
		clientHeight: { configurable: true, value: 100 },
		scrollHeight: { configurable: true, value: 1_000 },
	});

	expect(fireEvent.keyDown(navigation, { key: "ArrowDown" })).toBe(false);
	expect(navigation.scrollTop).toBe(18);
	fireEvent.keyDown(navigation, { key: "PageDown" });
	expect(navigation.scrollTop).toBe(118);
	fireEvent.keyDown(navigation, { key: "End" });
	expect(navigation.scrollTop).toBe(900);
	fireEvent.keyDown(navigation, { key: "Home" });
	expect(navigation.scrollTop).toBe(0);
	expect(fireEvent.keyDown(navigation, { ctrlKey: true, key: "End" })).toBe(
		true,
	);
	expect(navigation.scrollTop).toBe(0);
});

function response(): CommitFileDiffResponse {
	return {
		commitHash: "commit",
		compactLineCount: 0,
		compactLineSchema: "",
		compactLinesGzipBase64: "",
		compactSourceBundleGzipBase64: "",
		compactSourceSchema: "",
		hasDifferences: true,
		isBinary: false,
		isTruncated: false,
		lines: [],
		newLineEnding: null,
		newLineEndingOverrides: [],
		newMissingFinalNewline: false,
		oldLineEnding: null,
		oldLineEndingOverrides: [],
		oldMissingFinalNewline: false,
		path: "large.txt",
		status: "Added",
		truncationMessage: "",
		virtualChangeType: "Inserted",
		virtualLineCount: 101,
		virtualText: "line\n".repeat(100),
		virtualTextEncoding: "",
		virtualTextGzipBase64: "",
		viewMode: "SideBySide",
	};
}
