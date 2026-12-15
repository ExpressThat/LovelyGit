// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { createElement } from "react";
import { describe, expect, it, vi } from "vitest";
import type { RepositoryWorktreeItem } from "@/generated/types";
import type { WorktreeMutationController } from "../hooks/useWorktreeMutations";
import { filterWorktrees, WorktreeSection } from "./WorktreeSection";

describe("filterWorktrees", () => {
	it("matches branch name, path, and lock reason", () => {
		const worktrees = [
			worktree("C:/repo", "main"),
			worktree("C:/repo-linked", "feature/search", "maintenance"),
		];

		expect(filterWorktrees(worktrees, "feature")).toEqual([worktrees[1]]);
		expect(filterWorktrees(worktrees, "repo")).toEqual(worktrees);
		expect(filterWorktrees(worktrees, "maintenance")).toEqual([worktrees[1]]);
		expect(filterWorktrees(worktrees, "missing")).toEqual([]);
	});
});

describe("WorktreeSection", () => {
	it("handles WebView key events without a generated click or held-key duplicates", () => {
		const manage = vi.fn();
		const linked = worktree("C:/working/demo", "feature");
		render(
			createElement(WorktreeSection, {
				controller: {
					busyPath: null,
					manage,
				} as unknown as WorktreeMutationController,
				query: "",
				worktrees: [linked],
			}),
		);
		const row = screen.getByRole("button", { name: /feature worktree/ });
		row.focus();
		fireEvent.keyDown(row, { key: "Tab" });
		fireEvent.keyDown(row, { key: "Enter", repeat: true });
		expect(manage).not.toHaveBeenCalled();
		expect(fireEvent.keyDown(row, { key: "Enter" })).toBe(false);
		expect(manage).toHaveBeenCalledExactlyOnceWith("Open", linked);
		fireEvent.keyDown(row, { key: " " });
		expect(manage).toHaveBeenCalledTimes(2);
		fireEvent.click(row, { detail: 0 });
		expect(manage).toHaveBeenCalledTimes(3);
	});

	it("identifies the primary separately from the active checkout and opens it from the keyboard", async () => {
		const user = userEvent.setup();
		const primary = { ...worktree("C:/dock", "trunk"), isMain: true };
		const current = worktree("C:/repo", "feature");
		const manage = vi.fn();
		render(
			createElement(WorktreeSection, {
				controller: {
					busyPath: null,
					manage,
				} as unknown as WorktreeMutationController,
				query: "",
				worktrees: [current, primary],
			}),
		);
		const active = screen.getByRole("button", { name: /feature worktree/ });
		expect(active).toHaveAttribute("aria-current", "true");
		active.focus();
		await user.keyboard("{Enter}");
		const row = screen.getByRole("button", {
			name: /trunk worktree at C:.*Primary/,
		});
		expect(row).not.toHaveAttribute("aria-current");
		expect(row).toHaveTextContent("Primary");
		await user.click(row);
		expect(manage).not.toHaveBeenCalled();
		await user.keyboard("{Enter}");
		expect(manage).toHaveBeenCalledExactlyOnceWith("Open", primary);
		await user.keyboard(" ");
		expect(manage).toHaveBeenCalledTimes(2);
		expect(filterWorktrees([current, primary], "primary")).toEqual([primary]);
	});

	it("suppresses keyboard and double-click navigation during a mutation", async () => {
		const manage = vi.fn();
		render(
			createElement(WorktreeSection, {
				controller: {
					busyPath: "C:/busy",
					manage,
				} as unknown as WorktreeMutationController,
				query: "",
				worktrees: [worktree("C:/dock", "trunk")],
			}),
		);
		const row = screen.getByRole("button", { name: /trunk worktree/ });
		row.focus();
		await userEvent.setup().keyboard("{Enter} ");
		fireEvent.doubleClick(row);
		expect(manage).not.toHaveBeenCalled();
	});

	it("opens a linked worktree on double click", () => {
		const linked = worktree("C:/repo-linked", "feature/search");
		const manage = vi.fn();
		render(
			createElement(WorktreeSection, {
				controller: {
					busyPath: null,
					manage,
				} as unknown as WorktreeMutationController,
				query: "",
				worktrees: [linked],
			}),
		);

		fireEvent.doubleClick(
			screen.getByRole("button", {
				name: "feature/search worktree at C:/repo-linked",
			}),
		);
		expect(manage).toHaveBeenCalledWith("Open", linked);
	});

	it("starts worktree creation from the section header", () => {
		const setCreateBranchName = vi.fn();
		render(
			createElement(WorktreeSection, {
				controller: {
					busyPath: null,
					setCreateBranchName,
				} as unknown as WorktreeMutationController,
				query: "",
				worktrees: [worktree("C:/repo", "main")],
			}),
		);

		fireEvent.click(screen.getByRole("button", { name: "Create worktree" }));
		expect(setCreateBranchName).toHaveBeenCalledWith("");
	});

	it("disables creation while another worktree mutation is running", () => {
		render(
			createElement(WorktreeSection, {
				controller: {
					busyPath: "C:/repo-linked",
				} as unknown as WorktreeMutationController,
				query: "",
				worktrees: [worktree("C:/repo", "main")],
			}),
		);

		expect(
			screen.getByRole("button", { name: "Create worktree" }),
		).toBeDisabled();
	});

	it("includes lock state and reason in the worktree action name", () => {
		render(
			createElement(WorktreeSection, {
				controller: {
					busyPath: null,
				} as unknown as WorktreeMutationController,
				query: "",
				worktrees: [worktree("C:/locked", "feature/locked", "USB drive")],
			}),
		);

		expect(
			screen.getByRole("button", {
				name: "feature/locked worktree at C:/locked. Locked: USB drive",
			}),
		).toBeInTheDocument();
		expect(screen.queryByLabelText("Locked worktree")).not.toBeInTheDocument();
	});
});

function worktree(
	path: string,
	branchName: string,
	lockReason = "",
): RepositoryWorktreeItem {
	return {
		branchName,
		detachedHead: null,
		isMain: false,
		isCurrent: path === "C:/repo",
		isLocked: lockReason.length > 0,
		lockReason,
		path,
	};
}
