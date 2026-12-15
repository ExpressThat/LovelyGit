// @vitest-environment jsdom

import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import type { WorkingTreeChangedFile } from "@/generated/types";
import {
	BulkIndexActions,
	fileKey,
	selectedStashPaths,
	WorkingChangesHeader,
	WorkingChangesSkeleton,
} from "./WorkingChangesPanelParts";

describe("WorkingChangesHeader", () => {
	it("announces the count as one phrase while edits arrive and disappear", () => {
		const counts = (totalCount: number) => (
			<WorkingChangesHeader
				totalCount={totalCount}
				isLoading={false}
				onRefresh={vi.fn()}
			/>
		);
		const view = render(counts(0));
		const status = screen.getByRole("status");
		expect(status).toHaveAttribute("aria-atomic", "true");
		expect(status).toHaveAttribute("aria-live", "polite");
		expect(status).toHaveTextContent(/^0 changed files$/);
		view.rerender(counts(1));
		expect(status).toHaveTextContent(/^1 changed file$/);
		view.rerender(counts(2));
		expect(status).toHaveTextContent(/^2 changed files$/);
	});
	it("exposes a loading message without relying on motion", () => {
		render(<WorkingChangesSkeleton />);
		expect(screen.getByRole("status")).toHaveTextContent(
			"Loading working changes",
		);
	});
	it("blocks index changes while busy and allows only the available action on retry", () => {
		const onStageAll = vi.fn();
		const onUnstageAll = vi.fn();
		const controls = (busy: boolean) => (
			<BulkIndexActions
				canStage
				canUnstage={false}
				isBusy={busy}
				onStageAll={onStageAll}
				onUnstageAll={onUnstageAll}
			/>
		);
		const view = render(controls(true));
		const stage = screen.getByRole("button", { name: "Stage all" });
		const unstage = screen.getByRole("button", { name: "Unstage all" });
		fireEvent.click(stage);
		fireEvent.click(unstage);
		expect(onStageAll).not.toHaveBeenCalled();
		expect(onUnstageAll).not.toHaveBeenCalled();
		view.rerender(controls(false));
		expect(unstage).toBeDisabled();
		fireEvent.click(stage);
		expect(onStageAll).toHaveBeenCalledTimes(1);
	});
	it("disables refresh while a working-tree scan is active", () => {
		render(
			<WorkingChangesHeader isLoading onRefresh={vi.fn()} totalCount={1_800} />,
		);

		expect(
			screen.getByRole("button", { name: "Refresh working changes" }),
		).toBeDisabled();
	});

	it("explains when untracked discovery is still running", () => {
		render(
			<WorkingChangesHeader
				isLoading
				isStatusComplete={false}
				onRefresh={vi.fn()}
				totalCount={3}
			/>,
		);

		expect(screen.getByText("Finding untracked files…")).toBeVisible();
	});
});

describe("selectedStashPaths", () => {
	it("deduplicates staged and unstaged selections and excludes conflicts", () => {
		const staged = file("shared.txt", "Staged");
		const unstaged = file("shared.txt", "Unstaged");
		const untracked = file("new file.txt", "Untracked");
		const unmerged = file("conflict.txt", "Unmerged");

		expect(
			selectedStashPaths(
				{
					isComplete: true,
					staged: [staged],
					unstaged: [unstaged],
					untracked: [untracked],
					unmerged: [unmerged],
					totalCount: 4,
				},
				new Set([
					fileKey(staged),
					fileKey(unstaged),
					fileKey(untracked),
					fileKey(unmerged),
				]),
			),
		).toEqual(["shared.txt", "new file.txt"]);
	});
});

function file(
	path: string,
	group: WorkingTreeChangedFile["group"],
): WorkingTreeChangedFile {
	return {
		additions: 1,
		deletions: 0,
		group,
		isBinary: false,
		oldPath: null,
		path,
		status: "Modified",
	};
}
