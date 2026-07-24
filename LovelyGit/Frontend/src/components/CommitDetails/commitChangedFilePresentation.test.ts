import { describe, expect, it } from "vitest";
import type { CommitChangedFile } from "@/generated/types";
import {
	changedFileAccessibleLabel,
	changedFileDisplayPath,
	changedFileStatusLabel,
	shouldDescribeAsBinary,
} from "./commitChangedFilePresentation";

describe("commitChangedFilePresentation", () => {
	it.each([
		["ModeChanged", "File mode changed"],
		["SymlinkChanged", "Symbolic link changed"],
		["SubmoduleChanged", "Submodule changed"],
		["TypeChanged", "Type changed"],
	])("describes %s semantically", (status, expected) => {
		expect(changedFileStatusLabel(file(status))).toBe(expected);
	});

	it("does not mislabel a gitlink as a binary file", () => {
		const submodule = file("SubmoduleChanged", true);

		expect(shouldDescribeAsBinary(submodule)).toBe(false);
		expect(changedFileAccessibleLabel(submodule, true)).toBe(
			"deep/dependency, Submodule changed, 0 additions, 0 deletions",
		);
	});

	it("retains the binary qualifier for an ordinary binary file", () => {
		expect(changedFileAccessibleLabel(file("Modified", true), false)).toBe(
			"deep/dependency, Modified, binary",
		);
	});

	it("makes bidirectional and zero-width path controls explicit", () => {
		const unsafe = {
			...file("Added"),
			path: "src/invoice-\u202etxt\u200b.exe",
		};

		expect(changedFileDisplayPath(unsafe)).toBe(
			"src/invoice-[U+202E]txt[U+200B].exe",
		);
		expect(changedFileAccessibleLabel(unsafe, false)).toBe(
			"src/invoice-[right-to-left override, U+202E]txt[zero width space, U+200B].exe, Added",
		);
	});
});

function file(status: string, isBinary = false): CommitChangedFile {
	return {
		additions: 0,
		deletions: 0,
		isBinary,
		oldPath: null,
		path: "deep/dependency",
		status,
	};
}
