// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import { expect, it, vi } from "vitest";
import type { WorkingTreeChangedFile } from "@/generated/types";
import { ChangedFileRow } from "./WorkingChangedFileRow";

it("constrains a long renamed path to the available row width", () => {
	const oldPath = "legacy/an-exceptionally-long-source-日本語.txt";
	const path = "src/an-exceptionally-long-destination-日本語.txt";
	render(
		<ChangedFileRow
			file={file({ oldPath, path, status: "Renamed" })}
			onOpenBlame={vi.fn()}
			onOpenHistory={vi.fn()}
			onSelect={vi.fn()}
		/>,
	);

	const pathLabel = screen.getByTitle(`${oldPath} → ${path}`);
	expect(pathLabel).toHaveTextContent(`${oldPath} → ${path}`);
	expect(pathLabel.closest("button")).toHaveClass("w-full", "min-w-0");
});

it("uses the dense row treatment inside staged and unstaged lists", () => {
	const { container } = render(
		<ChangedFileRow
			compact
			file={file()}
			onOpenBlame={vi.fn()}
			onOpenHistory={vi.fn()}
			onSelect={vi.fn()}
		/>,
	);

	expect(container.firstElementChild).toHaveClass("min-h-7");
	expect(screen.getByTitle("src/file.txt").closest("button")).toHaveClass(
		"py-0.5",
	);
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
