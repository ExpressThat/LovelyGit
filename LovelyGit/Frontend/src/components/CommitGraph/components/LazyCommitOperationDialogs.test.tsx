// @vitest-environment jsdom

import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import type { CommitGraphRow } from "@/generated/types";
import {
	LazyCherryPickDialog,
	LazyReflogDialog,
	LazyRevertDialog,
	LazyStartBisectDialog,
} from "./LazyCommitOperationDialogs";

vi.mock("./StartBisectDialog", () => ({
	StartBisectDialog: ({ commit }: { commit: CommitGraphRow | null }) =>
		commit ? <div>Start bisect loaded</div> : null,
}));

vi.mock("./CherryPickDialog", () => ({
	CherryPickDialog: ({ commits }: { commits: CommitGraphRow[] | null }) =>
		commits?.length ? <div>Cherry-pick dialog loaded</div> : null,
}));

vi.mock("./RevertDialog", () => ({
	RevertDialog: ({ commits }: { commits: CommitGraphRow[] | null }) =>
		commits?.length ? <div>Revert dialog loaded</div> : null,
}));

vi.mock("./ReflogDialog", () => ({
	ReflogDialog: ({ branchName }: { branchName: string }) => (
		<div>Reflog for {branchName} loaded</div>
	),
}));

describe("LazyCommitOperationDialogs", () => {
	it("loads Start bisect only after a commit is selected", async () => {
		const props = {
			commit: null,
			onOpenChange: vi.fn(),
			onRepositoryChanged: vi.fn(),
			repositoryId: "repo",
		};
		const view = render(<LazyStartBisectDialog {...props} />);
		expect(screen.queryByText("Start bisect loaded")).not.toBeInTheDocument();

		view.rerender(
			<LazyStartBisectDialog {...props} commit={{} as CommitGraphRow} />,
		);
		expect(await screen.findByText("Start bisect loaded")).toBeVisible();
	});

	it("does not load a closed operation and renders it when activated", async () => {
		const props = {
			commits: null,
			currentBranchName: "main",
			onOpenChange: vi.fn(),
			onOpenWorkingChanges: vi.fn(),
			onRepositoryChanged: vi.fn(),
			repositoryId: "repo",
		};
		const view = render(<LazyRevertDialog {...props} />);
		expect(screen.queryByText("Revert dialog loaded")).not.toBeInTheDocument();
		view.rerender(
			<LazyRevertDialog {...props} commits={[{} as CommitGraphRow]} />,
		);
		expect(await screen.findByText("Revert dialog loaded")).toBeVisible();
	});

	it("reveals cherry-pick after selecting commits", async () => {
		const props = {
			commits: [{} as CommitGraphRow],
			currentBranchName: "main",
			onOpenChange: vi.fn(),
			onOpenWorkingChanges: vi.fn(),
			onRepositoryChanged: vi.fn(),
			repositoryId: "repo",
		};
		render(<LazyCherryPickDialog {...props} />);
		expect(await screen.findByText("Cherry-pick dialog loaded")).toBeVisible();
	});

	it("reveals the reflog for the selected branch", async () => {
		render(
			<LazyReflogDialog
				branchName="main"
				onClose={vi.fn()}
				onCreateBranch={vi.fn()}
				onReset={vi.fn()}
				repositoryId="repo"
			/>,
		);
		expect(await screen.findByText("Reflog for main loaded")).toBeVisible();
	});
});
