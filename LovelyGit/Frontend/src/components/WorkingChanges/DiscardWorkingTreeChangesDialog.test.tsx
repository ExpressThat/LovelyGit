// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import type { WorkingTreeChangedFile } from "@/generated/types";
import { DiscardWorkingTreeChangesDialog } from "./DiscardWorkingTreeChangesDialog";

describe("DiscardWorkingTreeChangesDialog", () => {
	it("quantifies mixed destructive outcomes and exposes the preview as a list", () => {
		renderDialog({
			files: [
				file("tracked.txt", "Unstaged"),
				file("new-1.txt", "Untracked"),
				file("new-2.txt", "Untracked"),
			],
		});

		expect(
			screen.getByRole("heading", { name: "Discard 3 changes?" }),
		).toBeVisible();
		expect(
			screen.getByText(
				"This will permanently discard changes in 1 tracked file and delete 2 untracked files from disk.",
			),
		).toBeVisible();
		expect(
			screen.getByRole("list", {
				name: "Changes that will be discarded",
			}),
		).toBeVisible();
		expect(screen.getAllByRole("listitem")).toHaveLength(3);
	});

	it("preserves complete safe identities for truncated and hostile paths", () => {
		const unsafePath = `invoice-\u202Etxt.exe`;
		renderDialog({ files: [file(unsafePath, "Untracked")] });

		const item = screen.getByRole("listitem", {
			name: "invoice-[right-to-left override, U+202E]txt.exe",
		});
		expect(item).toHaveTextContent("invoice-[U+202E]txt.exe");
		expect(item).toHaveAttribute("title", "invoice-[U+202E]txt.exe");
	});

	it.each([
		[
			"tracked",
			[file("tracked.txt", "Unstaged")],
			"This will permanently discard changes in 1 tracked file.",
		],
		[
			"untracked",
			[file("new.txt", "Untracked")],
			"This will permanently delete 1 untracked file from disk.",
		],
	])("describes a %s-only discard", (_name, files, description) => {
		renderDialog({ files });
		expect(screen.getByText(description)).toBeVisible();
	});

	it.each([
		true,
		false,
	])("keeps cancel available and prevents discard during a pending or failed review (%s)", async (checking) => {
		const user = userEvent.setup();
		const onConfirm = vi.fn();
		const onOpenChange = vi.fn();
		renderDialog({
			isReviewing: checking,
			reviewError: checking ? null : "File is missing.",
			onConfirm,
			onOpenChange,
		});
		expect(screen.getByRole(checking ? "status" : "alert")).toHaveTextContent(
			checking ? "Checking" : "File is missing.",
		);
		const discard = screen.getByRole("button", { name: "Discard changes" });
		expect(discard).toBeDisabled();
		await user.click(discard);
		expect(onConfirm).not.toHaveBeenCalled();
		await user.click(screen.getByRole("button", { name: "Cancel" }));
		expect(onOpenChange).toHaveBeenCalledWith(false, expect.any(Object));
	});

	it("confirms, cancels, and blocks both actions while discarding", async () => {
		const user = userEvent.setup();
		const onConfirm = vi.fn();
		const onOpenChange = vi.fn();
		const { rerender } = renderDialog({ onConfirm, onOpenChange });

		await user.click(screen.getByRole("button", { name: "Discard changes" }));
		expect(onConfirm).toHaveBeenCalledOnce();
		await user.click(screen.getByRole("button", { name: "Cancel" }));
		expect(onOpenChange).toHaveBeenCalledWith(false, expect.any(Object));

		rerender(
			<DiscardWorkingTreeChangesDialog
				files={[file("tracked.txt", "Unstaged")]}
				isDiscarding
				isOpen
				onConfirm={onConfirm}
				onOpenChange={onOpenChange}
			/>,
		);
		expect(screen.getByRole("button", { name: "Discarding" })).toBeDisabled();
		expect(screen.getByRole("button", { name: "Cancel" })).toBeDisabled();
	});
});

function renderDialog(
	overrides: Partial<
		Parameters<typeof DiscardWorkingTreeChangesDialog>[0]
	> = {},
) {
	const result = render(
		<DiscardWorkingTreeChangesDialog
			files={[file("tracked.txt", "Unstaged")]}
			isDiscarding={false}
			isOpen
			onConfirm={vi.fn()}
			onOpenChange={vi.fn()}
			{...overrides}
		/>,
	);
	return result;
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
		status: "Modified",
	};
}
