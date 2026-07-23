import { describe, expect, it } from "vitest";
import type {
	CommitFileDiffLine,
	WorkingTreeChangedFile,
} from "@/generated/types";
import {
	canMovePartialLines,
	isSameDiffLine,
	workingTreeDisplayPath,
	workingTreeHeadPath,
} from "./WorkingTreeFileDiffHelpers";

describe("isSameDiffLine", () => {
	it("matches combined deleted and inserted rows for a synthetic modified action", () => {
		const action = line({
			changeType: "Modified",
			newLineNumber: 1,
			newText: "# Branch managers - LovelyGit visual refresh retest",
			oldLineNumber: 1,
			oldText: "# Branch managers",
		});

		expect(
			isSameDiffLine(
				line({
					changeType: "Deleted",
					oldLineNumber: 1,
					text: "# Branch managers",
				}),
				action,
			),
		).toBe(true);
		expect(
			isSameDiffLine(
				line({
					changeType: "Inserted",
					newLineNumber: 1,
					text: "# Branch managers - LovelyGit visual refresh retest",
				}),
				action,
			),
		).toBe(true);
	});
});

describe("working-tree file presentation", () => {
	it("shows both paths for a rename", () => {
		expect(
			workingTreeDisplayPath(
				file({
					oldPath: "legacy/日本語.txt",
					path: "src/日本語.txt",
				}),
			),
		).toBe("legacy/日本語.txt → src/日本語.txt");
		expect(
			workingTreeHeadPath(
				file({
					oldPath: "legacy/日本語.txt",
					path: "src/日本語.txt",
				}),
			),
		).toBe("legacy/日本語.txt");
	});

	it("only permits partial actions when path identity is unchanged", () => {
		expect(canMovePartialLines(file({ group: "Staged" }))).toBe(true);
		expect(
			canMovePartialLines(
				file({
					group: "Staged",
					oldPath: "legacy/file.txt",
				}),
			),
		).toBe(false);
		expect(canMovePartialLines(file({ group: "Unmerged" }))).toBe(false);
	});
});

function line(line: Partial<CommitFileDiffLine>): CommitFileDiffLine {
	return {
		changeSpans: [],
		changeType: "",
		newChangeSpans: [],
		newLineNumber: null,
		newSyntaxSpans: [],
		newText: "",
		oldChangeSpans: [],
		oldLineNumber: null,
		oldSyntaxSpans: [],
		oldText: "",
		syntaxSpans: [],
		text: "",
		...line,
	};
}

function file(
	overrides: Partial<WorkingTreeChangedFile> = {},
): WorkingTreeChangedFile {
	return {
		additions: 1,
		deletions: 1,
		group: "Unstaged",
		isBinary: false,
		oldPath: null,
		path: "src/file.txt",
		status: "Modified",
		...overrides,
	};
}
