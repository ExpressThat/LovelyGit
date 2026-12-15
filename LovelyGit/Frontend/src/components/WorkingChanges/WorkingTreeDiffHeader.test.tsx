// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import { expect, it, vi } from "vitest";
import type { WorkingTreeChangedFile } from "@/generated/types";
import { WorkingTreeDiffHeader } from "./WorkingTreeDiffHeader";

it("keeps text display controls for ordinary text files", () => {
	render(<WorkingTreeDiffHeader file={file()} onClose={vi.fn()} />);

	expect(
		screen.getByRole("toolbar", { name: "Diff display controls" }),
	).toBeVisible();
});

it("keeps the filename and close action without stale status after staging", () => {
	render(<WorkingTreeDiffHeader file={file()} complete onClose={vi.fn()} />);
	expect(screen.getByTitle("src/file.txt")).toBeVisible();
	expect(screen.getByRole("button", { name: "Close diff" })).toBeEnabled();
	expect(screen.queryByRole("toolbar")).toBeNull();
	expect(screen.queryByText("Unstaged")).toBeNull();
	expect(screen.queryByText("Modified")).toBeNull();
});

it("omits irrelevant text controls for binary files", () => {
	render(<WorkingTreeDiffHeader file={file()} isBinary onClose={vi.fn()} />);

	expect(
		screen.queryByRole("toolbar", { name: "Diff display controls" }),
	).not.toBeInTheDocument();
});

it("shows and labels the complete original and destination paths", () => {
	const oldPath = "legacy/an-exceptionally-long-source-日本語.txt";
	const path = "src/an-exceptionally-long-destination-日本語.txt";
	render(
		<WorkingTreeDiffHeader
			file={file({ oldPath, path, status: "Renamed" })}
			onClose={vi.fn()}
		/>,
	);

	expect(screen.getByTitle(`${oldPath} → ${path}`)).toHaveTextContent(
		`${oldPath}→${path}`,
	);
});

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
