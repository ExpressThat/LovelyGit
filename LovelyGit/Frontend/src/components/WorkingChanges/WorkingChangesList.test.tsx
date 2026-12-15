// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import type { WorkingTreeChangedFile } from "@/generated/types";
import { WorkingChangesList, workingFilesOnly } from "./WorkingChangesList";

describe("WorkingChangesList bulk actions", () => {
	it("announces that discard applies to this page while staging still applies to all files", () => {
		const files = [file("working.txt", "Unstaged")];
		renderList(files, files, [], true);
		expect(screen.getByRole("button", { name: "Discard page" })).toBeEnabled();
		expect(
			screen.queryByRole("button", { name: "Discard all changes" }),
		).toBeNull();
		expect(
			screen.getByRole("button", { name: "Stage all changes" }),
		).toBeEnabled();
	});

	it("collapses each file list independently", () => {
		renderList([file("working.txt", "Unstaged")], []);
		const unstaged = screen.getByRole("button", { name: "Unstaged files (1)" });
		const staged = screen.getByRole("button", { name: "Staged files (0)" });

		fireEvent.click(unstaged);
		expect(unstaged).toHaveAttribute("aria-expanded", "false");
		expect(staged).toHaveAttribute("aria-expanded", "true");
		expect(
			screen.queryByRole("separator", {
				name: "Resize staged and unstaged lists",
			}),
		).toBeNull();
	});

	it("supports keyboard resizing while both lists are expanded", () => {
		renderList([file("working.txt", "Unstaged")], []);
		const unstagedSection = screen
			.getByRole("heading", { name: "Unstaged files (1)" })
			.closest("section");
		const splitter = screen.getByRole("separator", {
			name: "Resize staged and unstaged lists",
		});

		fireEvent.keyDown(splitter, { key: "ArrowDown" });
		expect(unstagedSection).toHaveStyle({ flexGrow: "1.1" });
		expect(splitter).toHaveAttribute("aria-valuenow", "55");
	});

	it("enables discard for an actionable file delivered in a stale bucket", () => {
		const visibleFile = file("deleted.txt", "Unstaged");
		renderList([visibleFile], workingFilesOnly([visibleFile]));

		expect(
			screen.getByRole("button", { name: "Discard all changes" }),
		).toBeEnabled();
		expect(
			screen.getByRole("button", { name: "Stage all changes" }),
		).toBeEnabled();
	});

	it("does not allow an unresolved conflict to be discarded as a normal edit", () => {
		const conflict = file("conflict.txt", "Unmerged");
		renderList([], workingFilesOnly([conflict]), [conflict]);

		expect(
			screen.getByRole("button", { name: "Discard all changes" }),
		).toBeDisabled();
	});

	it("reserves row space for conflicts while keeping an empty section compact", () => {
		const conflict = file("conflict.txt", "Unmerged");
		renderList([], [], [conflict]);

		expect(
			screen.getByRole("heading", { name: "Conflicts (1)" }).closest("section"),
		).toHaveStyle({ flexGrow: "0" });
		expect(
			screen
				.getByRole("heading", { name: "Staged files (0)" })
				.closest("section"),
		).not.toHaveAttribute("style");
	});

	it("constrains long paths to the section instead of creating a browser scrollbar", () => {
		renderList(
			[
				file(
					"src/a-very-long-directory-name/another-long-directory/日本語-file.txt",
					"Unstaged",
				),
			],
			[],
		);

		const section = screen
			.getByRole("heading", { name: "Unstaged files (1)" })
			.closest("section");
		expect(section?.querySelector(".custom-scrollbar")).toHaveClass(
			"overflow-x-hidden",
			"overflow-y-auto",
		);
	});

	it("keeps bulk controls compact so both lists retain more vertical space", () => {
		renderList([file("working.txt", "Unstaged")], []);

		expect(
			screen.getByRole("button", { name: "Stage all changes" }),
		).toHaveClass("h-7");
		expect(
			screen.getByRole("button", { name: "Unstage all changes" }).parentElement,
		).toHaveClass("[&>button]:h-6");
	});
});

function renderList(
	unstagedFiles: WorkingTreeChangedFile[],
	workingFiles: WorkingTreeChangedFile[],
	conflictFiles: WorkingTreeChangedFile[] = [],
	paged = false,
) {
	render(
		<WorkingChangesList
			conflictFiles={conflictFiles}
			isBusy={false}
			isLoading={false}
			onDiscardAll={vi.fn()}
			onDiscardSelected={vi.fn()}
			onIgnorePath={vi.fn()}
			onIndexCommand={vi.fn()}
			onOpenFileBlame={vi.fn()}
			onOpenFileHistory={vi.fn()}
			onSelectFile={vi.fn()}
			onToggleSelected={vi.fn()}
			paging={
				paged
					? {
							snapshotId: "sample",
							workingCount: 251,
							workingOffset: 250,
							unmergedCount: 0,
							stagedCount: 0,
							stagedOffset: 0,
							totalCount: 251,
							isLoading: false,
							loadPage: vi.fn(),
						}
					: null
			}
			selectedKeys={new Set()}
			stagedFiles={[]}
			unstagedFiles={unstagedFiles}
			workingFiles={workingFiles}
		/>,
	);
}

function file(
	path: string,
	group: WorkingTreeChangedFile["group"],
): WorkingTreeChangedFile {
	return {
		additions: 0,
		deletions: 1,
		group,
		isBinary: false,
		oldPath: null,
		path,
		status: "Deleted",
	};
}
