// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import { expect, it, vi } from "vitest";
import { CommitFileDiffHeader } from "./CommitFileDiffHeader";

const file = {
	additions: 0,
	deletions: 0,
	isBinary: false,
	oldPath: null,
	path: "src/shared.txt",
	status: "Modified",
};

it("hides unavailable line statistics for direct comparisons", () => {
	render(
		<CommitFileDiffHeader file={file} onClose={vi.fn()} showStats={false} />,
	);
	expect(screen.getByText("Modified")).toBeVisible();
	expect(screen.queryByText("+0 -0")).not.toBeInTheDocument();
});

it("keeps known line statistics for ordinary commit diffs", () => {
	render(<CommitFileDiffHeader file={file} onClose={vi.fn()} />);
	expect(screen.getByText("+0 -0")).toBeVisible();
});

it("keeps the filename independently visible from a long folder prefix", () => {
	render(
		<CommitFileDiffHeader
			file={{
				...file,
				path: "a/very/long/folder/important-configuration.ts",
			}}
			onClose={vi.fn()}
		/>,
	);

	expect(screen.getByText("a/very/long/folder/")).toHaveClass(
		"min-w-0",
		"truncate",
	);
	expect(screen.getByText("important-configuration.ts")).toHaveClass(
		"shrink-0",
		"truncate",
	);
});

it("omits text display controls for binary files", () => {
	render(
		<CommitFileDiffHeader
			file={{ ...file, isBinary: true }}
			onClose={vi.fn()}
		/>,
	);
	expect(
		screen.queryByRole("toolbar", { name: "Diff display controls" }),
	).not.toBeInTheDocument();
});

it("describes a mode change and omits irrelevant text controls", () => {
	render(
		<CommitFileDiffHeader
			file={{ ...file, status: "ModeChanged" }}
			onClose={vi.fn()}
		/>,
	);

	expect(screen.getByText("File mode changed")).toBeVisible();
	expect(
		screen.queryByRole("toolbar", { name: "Diff display controls" }),
	).not.toBeInTheDocument();
});

it("shows the complete original and destination paths for a rename", () => {
	const oldPath = "legacy/an-exceptionally-long-source-日本語.txt";
	const path = "src/an-exceptionally-long-destination-日本語.txt";
	render(
		<CommitFileDiffHeader
			file={{ ...file, oldPath, path, status: "Renamed" }}
			onClose={vi.fn()}
		/>,
	);

	expect(screen.getByTitle(`${oldPath} → ${path}`)).toHaveTextContent(
		`${oldPath}→${path}`,
	);
	expect(
		screen.queryByRole("toolbar", { name: "Diff display controls" }),
	).not.toBeInTheDocument();
});

it("exposes invisible path controls without changing the file identity", () => {
	render(
		<CommitFileDiffHeader
			file={{ ...file, path: "src/invoice-\u202etxt\u200b.exe" }}
			onClose={vi.fn()}
		/>,
	);

	expect(
		screen.getByTitle("src/invoice-[U+202E]txt[U+200B].exe"),
	).toHaveTextContent("src/invoice-[U+202E]txt[U+200B].exe");
	expect(
		screen.getByTitle("src/invoice-[U+202E]txt[U+200B].exe"),
	).toHaveAccessibleName(
		"src/invoice-[right-to-left override, U+202E]txt[zero width space, U+200B].exe",
	);
});
