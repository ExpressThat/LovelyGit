// @vitest-environment jsdom

import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import type {
	RepositoryWorktreeItem,
	WorktreeMutationAction,
} from "@/generated/types";
import { WorktreeContextMenu } from "./WorktreeContextMenu";

describe("WorktreeContextMenu", () => {
	it("keeps the primary accessible but disables linked-only commands", async () => {
		const onAction = vi.fn();
		const primary = { ...linkedWorktree(), isMain: true };
		renderMenu(primary, onAction);
		fireEvent.contextMenu(screen.getByRole("button", { name: "worktree row" }));
		for (const name of [/Lock worktree/, /Remove worktree/]) {
			const item = await screen.findByRole("menuitem", { name });
			expect(item).toHaveAttribute("aria-disabled", "true");
			fireEvent.click(item);
		}
		expect(onAction).not.toHaveBeenCalled();
		await userEvent.setup().click(screen.getByText("Open in LovelyGit"));
		expect(onAction).toHaveBeenCalledExactlyOnceWith("Open", primary);
	});

	it("restores the invoking row when the menu is dismissed", async () => {
		const user = userEvent.setup();
		const onAction = vi.fn();
		render(<button type="button">Other</button>);
		renderMenu(linkedWorktree(), onAction);
		await user.click(screen.getByText("Other"));
		const row = screen.getByRole("button", { name: "worktree row" });
		fireEvent.contextMenu(row);
		await screen.findByRole("menu");
		await user.keyboard("{Escape}");
		await waitFor(() => expect(row).toHaveFocus());
		expect(onAction).not.toHaveBeenCalled();
	});

	it("routes linked worktree actions", async () => {
		const user = userEvent.setup();
		const onAction = vi.fn();
		const worktree = linkedWorktree();
		renderMenu(worktree, onAction);

		fireEvent.contextMenu(screen.getByRole("button", { name: "worktree row" }));
		await user.click(await screen.findByText("Lock worktree…"));

		expect(onAction).toHaveBeenCalledWith("Lock", worktree);
	});

	it("protects the current worktree while keeping access actions available", async () => {
		const worktree = { ...linkedWorktree(), isCurrent: true };
		renderMenu(worktree, vi.fn());

		fireEvent.contextMenu(screen.getByRole("button", { name: "worktree row" }));

		expect(await screen.findByText("Open in LovelyGit")).toHaveAttribute(
			"aria-disabled",
			"true",
		);
		expect(screen.getByText("Lock worktree…")).toHaveAttribute(
			"aria-disabled",
			"true",
		);
		expect(screen.getByText("Remove worktree…")).toHaveAttribute(
			"aria-disabled",
			"true",
		);
		expect(screen.getByText("Reveal in file manager")).not.toHaveAttribute(
			"aria-disabled",
		);
	});

	it("requires unlocking a locked worktree before removal", async () => {
		const onAction = vi.fn();
		renderMenu({ ...linkedWorktree(), isLocked: true }, onAction);
		fireEvent.contextMenu(screen.getByRole("button", { name: "worktree row" }));
		const remove = await screen.findByRole("menuitem", {
			name: "Remove worktree…",
		});
		expect(remove).toHaveAttribute("aria-disabled", "true");
		fireEvent.click(remove);
		expect(onAction).not.toHaveBeenCalled();
		expect(screen.getByText("Unlock worktree")).not.toHaveAttribute(
			"aria-disabled",
		);
	});

	it("names detached worktree menus with their path", async () => {
		renderMenu(
			{ ...linkedWorktree(), branchName: null, path: "C:/detached-copy" },
			vi.fn(),
		);

		fireEvent.contextMenu(screen.getByRole("button", { name: "worktree row" }));

		expect(
			await screen.findByRole("menu", {
				name: "Detached HEAD worktree at C:/detached-copy",
			}),
		).toBeInTheDocument();
		expect(screen.getByTitle("C:/detached-copy")).toBeInTheDocument();
	});
});

function renderMenu(
	worktree: RepositoryWorktreeItem,
	onAction: (
		action: WorktreeMutationAction,
		worktree: RepositoryWorktreeItem,
	) => void,
) {
	return render(
		<WorktreeContextMenu
			disabled={false}
			onAction={onAction}
			worktree={worktree}
		>
			<button type="button">worktree row</button>
		</WorktreeContextMenu>,
	);
}

function linkedWorktree(): RepositoryWorktreeItem {
	return {
		branchName: "feature/worktree",
		detachedHead: null,
		isMain: false,
		isCurrent: false,
		isLocked: false,
		lockReason: "",
		path: "C:/repo-worktree",
	};
}
