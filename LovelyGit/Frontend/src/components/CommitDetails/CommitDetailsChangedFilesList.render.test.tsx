// @vitest-environment jsdom

import { fireEvent, render, screen, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import type { CommitChangedFile } from "@/generated/types";
import { CommitDetailsChangedFilesList } from "./CommitDetailsChangedFilesList";

describe("CommitDetailsChangedFilesList", () => {
	it("explains commits with no changed files", () => {
		render(<List files={[]} />);

		expect(
			screen.getByRole("region", { name: "Changed files" }),
		).toHaveAttribute("role", "region");
		expect(
			screen.getByRole("region", { name: "Changed files" }),
		).toHaveTextContent("No files changed against this parent.");
	});

	it("renders ordinary visible files and their actions directly", () => {
		const onSelectFile = vi.fn();
		render(<List files={files(3)} onSelectFile={onSelectFile} />);

		const list = screen.getByRole("list", { name: "Changed files" });
		expect(list).toHaveAttribute("data-changed-files-list", "ordinary");
		expect(list).toHaveAttribute("role", "list");
		expect(list).toHaveClass("overflow-x-hidden");
		expect(within(list).getAllByRole("listitem")).toHaveLength(3);
		expect(within(list).getAllByRole("listitem")[0]).toHaveAttribute(
			"role",
			"listitem",
		);
		expect(within(list).getAllByRole("listitem")[2]).toHaveAttribute(
			"aria-posinset",
			"3",
		);
		expect(within(list).getAllByRole("listitem")[2]).toHaveAttribute(
			"aria-setsize",
			"3",
		);
		expect(within(list).getAllByRole("button")).toHaveLength(3);
		expect(within(list).getAllByRole("button")[0]).toHaveClass(
			"min-w-0",
			"overflow-hidden",
		);
		within(list).getByTitle("src/file-0002.txt").click();
		expect(onSelectFile).toHaveBeenCalledWith(files(3)[2]);
	});

	it("bounds maximum commits while retaining the complete scroll range", () => {
		render(<List files={files(2_000)} />);

		const list = screen.getByRole("list", { name: "Changed files" });
		expect(list).toHaveAttribute("role", "list");
		const navigation = screen.getByRole("region", {
			name: "Changed files keyboard navigation",
		});
		expect(navigation).toHaveAttribute("data-changed-files-list", "virtual");
		expect(navigation).toHaveAttribute("tabindex", "0");
		expect(navigation).toHaveAttribute(
			"aria-keyshortcuts",
			"ArrowDown ArrowUp PageDown PageUp Home End",
		);
		expect(within(list).getAllByRole("button")).toHaveLength(10);
		expect(within(list).getAllByRole("listitem")[0]).toHaveAttribute(
			"role",
			"listitem",
		);
		expect(within(list).getAllByRole("listitem")[0]).toHaveAttribute(
			"aria-setsize",
			"2000",
		);
		expect(within(list).getByTitle("src/file-0000.txt")).toBeInTheDocument();
		expect(within(list).queryByTitle("src/file-1999.txt")).toBeNull();
		expect(list).toHaveStyle({ height: "84000px" });
	});

	it("enters and moves through a virtual list with arrow keys", () => {
		render(<List files={files(2_000)} />);

		const navigation = screen.getByRole("region", {
			name: "Changed files keyboard navigation",
		});
		const rows = within(navigation).getAllByRole("button");
		navigation.focus();

		expect(fireEvent.keyDown(navigation, { key: "ArrowDown" })).toBe(false);
		expect(rows[0]).toHaveFocus();
		expect(fireEvent.keyDown(rows[0], { key: "ArrowDown" })).toBe(false);
		expect(rows[1]).toHaveFocus();
		expect(
			fireEvent.keyDown(rows[1], { key: "ArrowDown", shiftKey: true }),
		).toBe(true);
		expect(rows[1]).toHaveFocus();
		expect(fireEvent.keyDown(rows[0], { key: "ArrowUp" })).toBe(false);
		expect(rows[0]).toHaveFocus();
	});

	it("shows a complete Unicode rename path and returns the renamed file", () => {
		const onSelectFile = vi.fn();
		const renamed: CommitChangedFile = {
			additions: 0,
			deletions: 0,
			isBinary: false,
			oldPath: "legacy/an-exceptionally-long-source-name.txt",
			path: "src/renamed-日本語-destination.txt",
			status: "Renamed",
		};
		render(<List files={[renamed]} onSelectFile={onSelectFile} />);

		const label =
			"legacy/an-exceptionally-long-source-name.txt → src/renamed-日本語-destination.txt";
		const row = screen.getByTitle(label);
		expect(row).toHaveTextContent(label);
		expect(row).toHaveTextContent("Renamed");
		expect(row).toHaveAccessibleName(`${label}, Renamed`);
		row.click();
		expect(onSelectFile).toHaveBeenCalledWith(renamed);
	});

	it("shows and announces invisible path controls explicitly", () => {
		render(
			<List
				files={[
					{
						additions: 1,
						deletions: 0,
						isBinary: false,
						oldPath: null,
						path: "src/invoice-\u202etxt\u200b.exe",
						status: "Added",
					},
				]}
			/>,
		);

		const row = screen.getByTitle("src/invoice-[U+202E]txt[U+200B].exe");
		expect(row).toHaveTextContent("src/invoice-[U+202E]txt[U+200B].exe");
		expect(row).toHaveAccessibleName(
			"src/invoice-[right-to-left override, U+202E]txt[zero width space, U+200B].exe, Added",
		);
	});

	it("announces status and grouped line totals for an exact file row", () => {
		render(
			<List
				files={[
					{
						additions: 12_345,
						deletions: 6_789,
						isBinary: false,
						oldPath: null,
						path: "src/large.ts",
						status: "Modified",
					},
				]}
				hasLineStats
			/>,
		);

		expect(screen.getByRole("button")).toHaveAccessibleName(
			"src/large.ts, Modified, 12,345 additions, 6,789 deletions",
		);
	});
});

function List({
	files: changedFiles,
	hasLineStats = false,
	onSelectFile = vi.fn(),
}: {
	files: CommitChangedFile[];
	hasLineStats?: boolean;
	onSelectFile?: (file: CommitChangedFile) => void;
}) {
	return (
		<CommitDetailsChangedFilesList
			files={changedFiles}
			hasLineStats={hasLineStats}
			onOpenBlame={vi.fn()}
			onOpenHistory={vi.fn()}
			onSelectFile={onSelectFile}
		/>
	);
}

function files(count: number): CommitChangedFile[] {
	return Array.from({ length: count }, (_, index) => ({
		additions: 0,
		deletions: 0,
		isBinary: false,
		oldPath: null,
		path: `src/file-${index.toString().padStart(4, "0")}.txt`,
		status: "Modified",
	}));
}
