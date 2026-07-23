// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, it, vi } from "vitest";
import type { WorkingTreeChangedFile } from "@/generated/types";
import { ChangedFileRow } from "./WorkingChangedFileRow";

it("constrains a long renamed path to the available row width", async () => {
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

	pathLabel.closest("button")?.focus();
	await userEvent.keyboard("{ContextMenu}");
	expect(
		await screen.findByRole("menu", {
			name: `Actions for ${oldPath} → ${path}`,
		}),
	).toBeVisible();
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

it("opens working-tree actions from the keyboard and returns focus", async () => {
	const user = userEvent.setup();
	render(
		<ChangedFileRow
			file={file()}
			onOpenBlame={vi.fn()}
			onOpenHistory={vi.fn()}
			onSelect={vi.fn()}
		/>,
	);
	const row = screen.getByRole("button", { name: /src\/file\.txt/ });
	row.focus();

	await user.keyboard("{Shift>}{F10}{/Shift}");
	expect(
		await screen.findByRole("menu", { name: "Actions for src/file.txt" }),
	).toBeVisible();
	expect(
		screen.getByRole("menuitem", { name: "View file history" }),
	).toHaveFocus();

	await user.keyboard("{Escape}");
	expect(row).toHaveFocus();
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
