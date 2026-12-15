// @vitest-environment jsdom

import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { PatchFileList } from "./PatchFileList";

function createFiles(count: number) {
	return Array.from({ length: count }, (_, index) => ({
		additions: index + 1,
		deletions: index,
		path: `src/file-${index.toString().padStart(4, "0")}.ts`,
	}));
}

describe("PatchFileList", () => {
	it("keeps ordinary previews fully mounted", () => {
		render(<PatchFileList files={createFiles(3)} />);

		expect(
			screen.getByRole("list", { name: "Patch files" }),
		).not.toHaveAttribute("data-patch-file-list");
		expect(screen.getAllByRole("listitem")).toHaveLength(3);
		expect(screen.getByText("src/file-0002.ts")).toBeInTheDocument();
	});

	it.each([
		3, 5000,
	])("shows inverse counts for %i files without changing the source", (count) => {
		const files = createFiles(count);
		render(<PatchFileList files={files} reverse />);
		const first = within(screen.getAllByRole("listitem")[0]);
		expect(first.getByText("+0")).toBeVisible();
		expect(first.getByText("−1")).toBeVisible();
		expect(files[0].additions).toBe(1);
	});
	it("exposes a keyboard scroll target only for long lists and marks invisible path characters", () => {
		const { rerender } = render(
			<PatchFileList
				files={[{ path: "a\u202E.txt", additions: 0, deletions: 0 }]}
			/>,
		);
		expect(screen.getByText(/U\+202E/)).toBeInTheDocument();
		expect(screen.getByRole("region")).not.toHaveAttribute("tabindex");
		for (const count of [9, 5000]) {
			rerender(<PatchFileList files={createFiles(count)} />);
			expect(
				screen.getByRole("region", { name: "Changed files" }),
			).toHaveAttribute("tabindex", "0");
		}
	});

	it("bounds maximum previews while retaining their complete scroll range", () => {
		render(<PatchFileList files={createFiles(5_000)} />);

		const list = screen.getByRole("list", { name: "Patch files" });
		expect(list).toHaveAttribute("data-patch-file-list", "virtual");
		expect(within(list).getAllByRole("listitem")).toHaveLength(9);
		expect(within(list).getByText("src/file-0000.ts")).toBeInTheDocument();
		expect(list).toHaveStyle({ height: "160000px" });
	});
});
