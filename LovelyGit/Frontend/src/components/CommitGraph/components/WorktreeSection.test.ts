// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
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
		isCurrent: path === "C:/repo",
		isLocked: lockReason.length > 0,
		lockReason,
		path,
	};
}
