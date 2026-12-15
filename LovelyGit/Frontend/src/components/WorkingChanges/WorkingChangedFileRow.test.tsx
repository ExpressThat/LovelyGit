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

it("names file changes semantically and omits zero-value visual clutter", () => {
	render(
		<ChangedFileRow
			compact
			file={file()}
			onOpenBlame={vi.fn()}
			onOpenHistory={vi.fn()}
			onSelect={vi.fn()}
		/>,
	);

	expect(
		screen.getByRole("button", {
			name: "src/file.txt, Modified, 0 additions, 0 deletions",
		}),
	).toBeVisible();
	expect(screen.queryByText("+0")).toBeNull();
	expect(screen.queryByText("-0")).toBeNull();
});

it("announces singular additions and deletions correctly", () => {
	render(
		<ChangedFileRow
			file={file({ additions: 1, deletions: 1 })}
			onOpenBlame={vi.fn()}
			onOpenHistory={vi.fn()}
			onSelect={vi.fn()}
		/>,
	);
	expect(
		screen.getByRole("button", {
			name: "src/file.txt, Modified, 1 addition, 1 deletion",
		}),
	).toBeVisible();
});

it("keeps exact non-zero figures visible while exposing a binary summary", () => {
	render(
		<ChangedFileRow
			file={file({ additions: 1_000, deletions: 20, isBinary: true })}
			onOpenBlame={vi.fn()}
			onOpenHistory={vi.fn()}
			onSelect={vi.fn()}
		/>,
	);

	expect(
		screen.getByRole("button", {
			name: "src/file.txt, Modified, binary, 1,000 additions, 20 deletions",
		}),
	).toBeVisible();
	expect(screen.getByText("+1,000").closest("[aria-hidden]")).toHaveAttribute(
		"aria-hidden",
		"true",
	);
	expect(screen.getByText("-20").closest("[aria-hidden]")).toHaveAttribute(
		"aria-hidden",
		"true",
	);
});

it("keeps the single-file action visible, compact, and path-specific", async () => {
	const user = userEvent.setup();
	const onAction = vi.fn();
	render(
		<ChangedFileRow
			compact
			file={file({ group: "Unstaged" })}
			onAction={onAction}
			onOpenBlame={vi.fn()}
			onOpenHistory={vi.fn()}
			onSelect={vi.fn()}
			rowActionLabel="Stage"
		/>,
	);

	const row = screen.getByTitle("src/file.txt").closest("button");
	const action = screen.getByRole("button", {
		name: "Stage src/file.txt",
	});
	expect(row).not.toBeNull();
	expect(action).toHaveClass("inline-flex", "size-6");
	expect(action).not.toHaveClass("hidden");
	expect(action).toHaveAttribute("title", "Stage src/file.txt");

	row?.focus();
	await user.tab();
	expect(action).toHaveFocus();
	await user.keyboard("{Enter}");
	expect(onAction).toHaveBeenCalledOnce();
});

it("returns keyboard focus to the source-list header after moving a file", async () => {
	const user = userEvent.setup();
	render(
		<section>
			<header>
				<button type="button">Unstaged files</button>
			</header>
			<div>
				<ChangedFileRow
					file={file({ group: "Unstaged" })}
					onAction={vi.fn()}
					onOpenBlame={vi.fn()}
					onOpenHistory={vi.fn()}
					onSelect={vi.fn()}
					rowActionLabel="Stage"
				/>
			</div>
		</section>,
	);

	const action = screen.getByRole("button", { name: "Stage src/file.txt" });
	action.focus();
	await user.keyboard("{Enter}");

	expect(screen.getByRole("button", { name: "Unstaged files" })).toHaveFocus();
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
